using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityInfrastructureFailureTests(PostgresFixture postgres)
{
    private sealed class Fault(Exception error):DbCommandInterceptor
    {
        private int armed;
        public void Arm()=>Interlocked.Exchange(ref armed,1);
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
        {
            if(command.CommandText.Contains("activities.pause_intervals",StringComparison.Ordinal)&&Interlocked.Exchange(ref armed,0)==1)throw error;
            return ValueTask.FromResult(result);
        }
    }
    [Theory]
    [InlineData("ux_activity_pause_intervals_open",409,"activity_concurrency_conflict")]
    [InlineData("ux_activity_pause_intervals_opened_sequence",409,"activity_concurrency_conflict")]
    [InlineData("ux_activity_lifecycle_operations_sequence",409,"activity_concurrency_conflict")]
    [InlineData("pk_activity_lifecycle_operations",500,"internal_error")]
    [InlineData("unknown_constraint",500,"internal_error")]
    [InlineData("transient",503,"service_unavailable")]
    public async Task Only_actual_known_race_categories_are_translated_and_no_partial_candidate_is_persisted(string constraint,int status,string code)
    {
        var ct=TestContext.Current.CancellationToken;
        Exception error=constraint=="transient"?new InvalidOperationException("PRIVATE-EF",new NpgsqlException("PRIVATE-DB",new TimeoutException())):
            new DbUpdateException("PRIVATE-DB",new PostgresException("PRIVATE-DB","ERROR","ERROR","23505",constraintName:constraint));
        var fault=new Fault(error);using var factory=new PaceApiFactory(postgres.ConnectionString,configureServices:s=>s.AddDbContextFactory<PaceDbContext>(o=>o.AddInterceptors(fault)));
        var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);var run=await ActivityLifecycleEndpointTests.Start(factory,client,owner);
        fault.Arm();using var response=await ActivityLifecycleEndpointTests.Change(client,run.Id,"pause",2,run.Start.AddMinutes(1));await ProblemContractAssertions.AssertProblem(response,status,code);
        Assert.DoesNotContain("PRIVATE-DB",await response.Content.ReadAsStringAsync(ct));Assert.DoesNotContain("PRIVATE-DB",string.Join("\n",factory.Logs.Messages));
        await using var scope=factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PaceDbContext>();var root=await db.RunningActivities.AsNoTracking().SingleAsync(x=>x.Id==run.Id,ct);
        Assert.Equal(1,root.LastSequenceNumber);Assert.Empty(await db.ActivityPauses.Where(x=>x.ActivityId==run.Id).ToListAsync(ct));Assert.Equal(1,await db.ActivityOperations.CountAsync(x=>x.ActivityId==run.Id,ct));
    }
}
