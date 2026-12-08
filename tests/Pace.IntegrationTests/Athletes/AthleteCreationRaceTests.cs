using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Pace.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Athletes;
using Pace.Infrastructure.Athletes;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class AthleteCreationRaceTests(PostgresFixture postgres)
{
    private sealed class GatedRepository(EfAthleteRepository inner,AthleteRaceGate gate):IAthleteRepository
    {
        public Task<Result<Athlete?>> FindByOwnerAsync(Guid owner,CancellationToken ct)=>inner.FindByOwnerAsync(owner,ct);
        public Task<Result<bool>> IsUsernameTakenAsync(string name,Guid? excluding,CancellationToken ct)=>inner.IsUsernameTakenAsync(name,excluding,ct);
        public Task<Result<Athlete>> SaveChangesAsync(Athlete candidate,Guid original,bool changed,CancellationToken ct)=>inner.SaveChangesAsync(candidate,original,changed,ct);
        public async Task<Result<Athlete>> CreateAsync(Athlete athlete,CancellationToken ct){await gate.ArriveAsync(ct);return await inner.CreateAsync(athlete,ct);}
    }
    [Theory][InlineData(true)][InlineData(false)]
    public async Task Twenty_creates_across_two_hosts_have_one_winner(bool sameOwner)
    {
        var ct=TestContext.Current.CancellationToken;
        using var first=new PaceApiFactory(postgres.ConnectionString);using var second=new PaceApiFactory(postgres.ConnectionString);
        var gate=new AthleteRaceGate(20);
        using var host1=first.WithWebHostBuilder(b=>b.ConfigureServices(s=>{s.AddScoped<EfAthleteRepository>();s.Replace(ServiceDescriptor.Scoped<IAthleteRepository>(sp=>new GatedRepository(sp.GetRequiredService<EfAthleteRepository>(),gate)));}));
        using var host2=second.WithWebHostBuilder(b=>b.ConfigureServices(s=>{s.AddScoped<EfAthleteRepository>();s.Replace(ServiceDescriptor.Scoped<IAthleteRepository>(sp=>new GatedRepository(sp.GetRequiredService<EfAthleteRepository>(),gate)));}));
        var owner=await AthleteTestData.RegisterAsync(first,true,ct);
        var clients=new List<HttpClient>();var name="a"+Guid.NewGuid().ToString("N")[..20];
        try
        {
            for(var i=0;i<20;i++)
            {
                var data=sameOwner?owner:await AthleteTestData.RegisterAsync(first,true,ct);
                var client=(i%2==0?host1:host2).CreateClient();client.DefaultRequestHeaders.Authorization=new("Bearer",(i%2==0?first:second).Oidc.Token(data.Subject,scope:""));clients.Add(client);
            }
            var responses=await Task.WhenAll(clients.Select(c=>c.PostAsJsonAsync("/api/v1/athletes",new{username=name,displayName="Runner"},ct)));
            try
            {
                Assert.Single(responses,r=>(int)r.StatusCode==201);
                await using var scope=first.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PaceDbContext>();
                Assert.Equal(1,await db.Athletes.CountAsync(a=>a.Username==new Username(name),ct));
                if(sameOwner)Assert.Equal(1,await db.Athletes.CountAsync(a=>a.IdentityId==owner.IdentityId,ct));
                foreach(var response in responses.Where(r=>(int)r.StatusCode!=201))await ProblemContractAssertions.AssertProblem(response,409,sameOwner?"athlete_already_exists":"username_already_taken");
            }
            finally{foreach(var response in responses)response.Dispose();}
        }
        finally{foreach(var client in clients)client.Dispose();}
    }
}
