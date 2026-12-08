using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class AthleteNoOpTests(PostgresFixture postgres)
{
    private sealed class Queries:DbCommandInterceptor
    {
        public ConcurrentQueue<string> Commands {get;}=new();
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
        {Commands.Enqueue(command.CommandText);return ValueTask.FromResult(result);}
    }
    [Fact]
    public async Task Noop_uses_final_owner_version_lock_without_update()
    {
        var setup=await UpdateAthleteEndpointTests.Setup(postgres);using var factory=setup.Factory;using var client=setup.Client;
        var queries=new Queries();
        using var host=factory.WithWebHostBuilder(b=>b.ConfigureServices(s=>s.AddDbContextFactory<PaceDbContext>(o=>o.AddInterceptors(queries))));
        using var captured=host.CreateClient();captured.DefaultRequestHeaders.Authorization=client.DefaultRequestHeaders.Authorization;
        using var response=await UpdateAthleteEndpointTests.Patch(captured,"{\"displayName\":\"Original name\"}",setup.Tag);
        Assert.Equal(200,(int)response.StatusCode);Assert.Equal(setup.Tag,response.Headers.ETag!.ToString());
        Assert.Contains(queries.Commands,sql=>sql.Contains("FOR UPDATE",StringComparison.Ordinal) && sql.Contains("identity_id",StringComparison.Ordinal) && sql.Contains("version",StringComparison.Ordinal));
        Assert.DoesNotContain(queries.Commands,sql=>sql.TrimStart().StartsWith("UPDATE",StringComparison.OrdinalIgnoreCase));
    }
    [Fact]
    public async Task Noop_final_check_rejects_revision_committed_after_its_preflight()
    {
        var ct=TestContext.Current.CancellationToken;var setup=await UpdateAthleteEndpointTests.Setup(postgres);using var factory=setup.Factory;using var client=setup.Client;
        await using var scope=factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        var id=setup.Profile.GetProperty("id").GetGuid();var owner=await db.Athletes.Where(a=>a.Id==id).Select(a=>a.IdentityId).SingleAsync(ct);
        var repo=scope.ServiceProvider.GetRequiredService<Pace.Application.Athletes.IAthleteRepository>();
        var original=(await repo.FindByOwnerAsync(owner,ct)).Value!;var other=(await repo.FindByOwnerAsync(owner,ct)).Value!;
        var version=other.Version;other.ApplyProfileChanges(other.Username.Value,"Committed concurrent edit",other.HeightCm,other.WeightKg,other.PreferredDistanceUnit,DateTime.UtcNow);
        Assert.True((await repo.SaveChangesAsync(other,version,true,ct)).IsSuccess);
        var result=await repo.SaveChangesAsync(original,original.Version,false,ct);
        Assert.Equal("athlete_concurrency_conflict",result.Error?.Code);
        var current=(await repo.FindByOwnerAsync(owner,ct)).Value!;Assert.Equal(other.Version,current.Version);Assert.Equal("Committed concurrent edit",current.DisplayName.Value);
    }

}
