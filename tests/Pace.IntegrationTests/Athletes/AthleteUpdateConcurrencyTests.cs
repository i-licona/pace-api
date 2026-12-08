using System.Net.Http.Json;
using System.Text.Json;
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
public sealed class AthleteUpdateConcurrencyTests(PostgresFixture postgres)
{
    private sealed class GatedRepository(EfAthleteRepository inner,AthleteRaceGate gate):IAthleteRepository
    {
        public Task<Result<Athlete?>> FindByOwnerAsync(Guid owner,CancellationToken ct)=>inner.FindByOwnerAsync(owner,ct);
        public Task<Result<bool>> IsUsernameTakenAsync(string name,Guid? excluding,CancellationToken ct)=>inner.IsUsernameTakenAsync(name,excluding,ct);
        public Task<Result<Athlete>> CreateAsync(Athlete athlete,CancellationToken ct)=>inner.CreateAsync(athlete,ct);
        public async Task<Result<Athlete>> SaveChangesAsync(Athlete athlete,Guid version,bool changed,CancellationToken ct){await gate.ArriveAsync(ct);return await inner.SaveChangesAsync(athlete,version,changed,ct);}
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task Concurrent_updates_or_renames_have_one_winner_and_preserve_loser(bool rename)
    {
        var ct=TestContext.Current.CancellationToken;
        var setup=await UpdateAthleteEndpointTests.Setup(postgres);using var first=setup.Factory;using var baseline=setup.Client;
        using var second=new PaceApiFactory(postgres.ConnectionString);
        var owner2=await AthleteTestData.RegisterAsync(second,true,ct);using var client2=owner2.Client(second);
        using var created2=await client2.PostAsJsonAsync("/api/v1/athletes",new{username="a"+Guid.NewGuid().ToString("N")[..20],displayName="Second owner"},ct);
        Assert.Equal(201,(int)created2.StatusCode);
        var gate=new AthleteRaceGate(2);
        using var host1=first.WithWebHostBuilder(b=>b.ConfigureServices(s=>{s.AddScoped<EfAthleteRepository>();s.Replace(ServiceDescriptor.Scoped<IAthleteRepository>(sp=>new GatedRepository(sp.GetRequiredService<EfAthleteRepository>(),gate)));}));
        using var host2=second.WithWebHostBuilder(b=>b.ConfigureServices(s=>{s.AddScoped<EfAthleteRepository>();s.Replace(ServiceDescriptor.Scoped<IAthleteRepository>(sp=>new GatedRepository(sp.GetRequiredService<EfAthleteRepository>(),gate)));}));
        using var a=host1.CreateClient();using var b=host2.CreateClient();a.DefaultRequestHeaders.Authorization=baseline.DefaultRequestHeaders.Authorization;
        // Each host signs against its own real discovery key.
        if(rename)b.DefaultRequestHeaders.Authorization=client2.DefaultRequestHeaders.Authorization;
        else
        {
            b.DefaultRequestHeaders.Authorization=new("Bearer",second.Oidc.Token(setup.Owner.Subject,scope:""));
        }
        var name="r"+Guid.NewGuid().ToString("N")[..20];var body=rename?JsonSerializer.Serialize(new{username=name}):"{\"displayName\":\"Concurrent edit\"}";
        var responses=await Task.WhenAll(UpdateAthleteEndpointTests.Patch(a,body,setup.Tag),UpdateAthleteEndpointTests.Patch(b,body,rename?created2.Headers.ETag!.ToString():setup.Tag));
        try
        {
            Assert.Single(responses,r=>(int)r.StatusCode==200);
            var loser=Assert.Single(responses,r=>(int)r.StatusCode!=200);await ProblemContractAssertions.AssertProblem(loser,rename?409:412,rename?"username_already_taken":"athlete_concurrency_conflict");Assert.Null(loser.Headers.ETag);
            using var one=await baseline.GetAsync("/api/v1/athletes/me",ct);using var two=await client2.GetAsync("/api/v1/athletes/me",ct);
            if(rename)
            {
                var p1=await one.Content.ReadFromJsonAsync<JsonElement>(ct);var p2=await two.Content.ReadFromJsonAsync<JsonElement>(ct);
                Assert.Single(new[]{p1,p2},p=>p.GetProperty("username").GetString()==name);
                if((int)responses[0].StatusCode!=200)Assert.Equal(setup.Tag,one.Headers.ETag!.ToString());
                else Assert.Equal(created2.Headers.ETag,two.Headers.ETag);
            }
            else Assert.NotEqual(setup.Tag,one.Headers.ETag!.ToString());
        }
        finally{foreach(var response in responses)response.Dispose();}
    }
}
