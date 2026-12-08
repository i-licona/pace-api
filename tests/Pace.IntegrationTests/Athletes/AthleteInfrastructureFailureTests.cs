using System.Data.Common;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pace.Application.Athletes;
using Pace.Infrastructure.Athletes;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class AthleteInfrastructureFailureTests(PostgresFixture postgres)
{
    private sealed class Fault(Exception error):DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
        {
            if(command.CommandText.Contains("INSERT INTO athletes.athletes",StringComparison.Ordinal))throw error;
            return ValueTask.FromResult(result);
        }
    }
    [Theory]
    [InlineData("ux_athletes_identity_id",409,"athlete_already_exists")]
    [InlineData("ux_athletes_username",409,"username_already_taken")]
    [InlineData("unrelated_unique_constraint",500,"internal_error")]
    [InlineData("transient",503,"service_unavailable")]
    public async Task Classifies_only_named_constraints_and_known_transients(string constraint,int status,string code)
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await AthleteTestData.RegisterAsync(factory,true,ct);
        Exception failure=constraint=="transient"?new InvalidOperationException("PRIVATE-wrapper",new NpgsqlException("PRIVATE-database",new TimeoutException())):
            new DbUpdateException("PRIVATE-database",new PostgresException("PRIVATE-database","ERROR","ERROR","23505",constraintName:constraint));
        using var host=factory.WithWebHostBuilder(b=>b.ConfigureServices(s=>s.AddDbContextFactory<PaceDbContext>(o=>o.AddInterceptors(new Fault(failure)))));
        using var client=host.CreateClient();client.DefaultRequestHeaders.Authorization=new("Bearer",factory.Oidc.Token(owner.Subject,scope:""));
        using var response=await client.PostAsJsonAsync("/api/v1/athletes",new{username="a"+Guid.NewGuid().ToString("N")[..20],displayName="Private name sentinel"},ct);
        await ProblemContractAssertions.AssertProblem(response,status,code);Assert.DoesNotContain("PRIVATE-database",await response.Content.ReadAsStringAsync(ct));
        Assert.DoesNotContain("Private name sentinel",string.Join("\n",factory.Logs.Messages));
    }
    private sealed class Factory(string connection):IDbContextFactory<PaceDbContext>
    {
        public PaceDbContext CreateDbContext()=>new(new DbContextOptionsBuilder<PaceDbContext>().UseNpgsql(connection, o => o.UseNetTopologySuite()).Options);
    }
    [Fact]
    public async Task Real_refused_connection_is_unavailable_for_athlete_read_and_preflight()
    {
        var ct=TestContext.Current.CancellationToken;
        var repo=new EfAthleteRepository(new Factory("Host=127.0.0.1;Port=1;Database=pace_test;Username=pace_test;Timeout=1"));
        Assert.Equal("service_unavailable",(await repo.FindByOwnerAsync(Guid.NewGuid(),ct)).Error?.Code);
        Assert.Equal("service_unavailable",(await repo.IsUsernameTakenAsync("runner",null,ct)).Error?.Code);
    }
}
