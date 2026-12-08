using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityCommitUncertaintyTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Finish_commit_uncertainty_preserves_slot_state_and_old_replay_cannot_change_the_new_run(bool afterCommit, bool paused)
    {
        var ct = TestContext.Current.CancellationToken;
        var fault = new ActivityFaultInterceptor(afterCommit);
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            configureServices: services => services.AddDbContextFactory<PaceDbContext>(options => options.AddInterceptors(fault)));
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        var old = await ActivityLifecycleEndpointTests.Start(factory, client, owner);
        if (paused)
        {
            using var pause = await ActivityLifecycleEndpointTests.Change(client, old.Id, "pause", 2, old.Start.AddMinutes(5));
            Assert.Equal(200, (int)pause.StatusCode);
        }
        var before = await ActivityProcessingTestData.CaptureAsync(factory, old.Id);
        var operation = Guid.NewGuid();
        var sequence = paused ? 3 : 2;
        var finishAt = old.Start.AddMinutes(10);
        fault.Arm();
        using var failed = await ActivityLifecycleEndpointTests.Change(client, old.Id, "finish", sequence, finishAt, operation);
        await ProblemContractAssertions.AssertProblem(failed, 503, "service_unavailable");
        using var fresh = new PaceApiFactory(postgres.ConnectionString);
        using var retry = owner.Client(fresh);
        var start = new ActivityStartInput(Guid.NewGuid(), Guid.NewGuid(), 1, old.Start);
        if (!afterCommit)
        {
            Assert.Equal(before, await ActivityProcessingTestData.CaptureAsync(fresh, old.Id));
            using var blocked = await retry.PostAsJsonAsync("/api/v1/activities", start, ct);
            await ProblemContractAssertions.AssertProblem(blocked, 409, "active_activity_exists");
            await using (var scope = fresh.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
                Assert.False(await db.ActivityOperations.AnyAsync(x => x.OperationId == start.OperationId || x.OperationId == operation, ct));
                Assert.False(await db.RunningActivities.AnyAsync(x => x.Id == start.ActivityId, ct));
            }
            using var acceptedFinish = await ActivityLifecycleEndpointTests.Change(retry, old.Id, "finish", sequence, finishAt, operation);
            Assert.Equal(202, (int)acceptedFinish.StatusCode);
            Assert.Equal("false", Assert.Single(acceptedFinish.Headers.GetValues("Idempotency-Replayed")));
        }
        var frozen = await ActivityProcessingTestData.CaptureAsync(fresh, old.Id);
        using var detail = await retry.GetAsync($"/api/v1/activities/{old.Id}", ct);
        Assert.Equal(200, (int)detail.StatusCode);
        var originalOutcome = await detail.Content.ReadAsStringAsync(ct);
        using var started = await retry.PostAsJsonAsync("/api/v1/activities", start, ct);
        Assert.Equal(201, (int)started.StatusCode);
        var newRoot = await ActivityProcessingTestData.CaptureAsync(fresh, start.ActivityId);
        using var anotherHost = new PaceApiFactory(postgres.ConnectionString);
        using var resend = owner.Client(anotherHost);
        using var replay = await ActivityLifecycleEndpointTests.Change(resend, old.Id, "finish", sequence, finishAt, operation);
        Assert.Equal(202, (int)replay.StatusCode);
        Assert.Equal("true", Assert.Single(replay.Headers.GetValues("Idempotency-Replayed")));
        Assert.Equal(originalOutcome, await replay.Content.ReadAsStringAsync(ct));
        Assert.Equal(frozen, await ActivityProcessingTestData.CaptureAsync(anotherHost, old.Id));
        Assert.Equal(newRoot, await ActivityProcessingTestData.CaptureAsync(anotherHost, start.ActivityId));
        await using var check = anotherHost.Services.CreateAsyncScope();
        var context = check.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.Equal(1, await context.ActivityOperations.CountAsync(x => x.OperationId == operation, ct));
        Assert.Equal(sequence, (await context.RunningActivities.AsNoTracking().SingleAsync(x => x.Id == old.Id, ct)).LastSequenceNumber);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task Commit_fault_never_causes_hidden_reapply_and_retry_reconciles_actual_database(bool afterCommit)
    {
        var ct=TestContext.Current.CancellationToken;var fault=new ActivityFaultInterceptor(afterCommit);
        using var factory=new PaceApiFactory(postgres.ConnectionString,configureServices:s=>s.AddDbContextFactory<PaceDbContext>(o=>o.AddInterceptors(fault)));
        var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);
        var id=Guid.NewGuid();var body=new{activityId=id,operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=StartActivityEndpointTests.Now().AddHours(-1)};
        fault.Arm();using var failed=await client.PostAsJsonAsync("/api/v1/activities",body,ct);await ProblemContractAssertions.AssertProblem(failed,503,"service_unavailable");
        await using(var scope=factory.Services.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<PaceDbContext>();Assert.Equal(afterCommit?1:0,await db.RunningActivities.CountAsync(x=>x.Id==id,ct));Assert.Equal(afterCommit?1:0,await db.ActivityOperations.CountAsync(x=>x.ActivityId==id,ct));
        }
        using var fresh=new PaceApiFactory(postgres.ConnectionString);using var retry=owner.Client(fresh);
        using var response=await retry.PostAsJsonAsync("/api/v1/activities",body,ct);Assert.Equal(afterCommit?200:201,(int)response.StatusCode);
        Assert.Equal(afterCommit?"true":"false",Assert.Single(response.Headers.GetValues("Idempotency-Replayed")));
    }
}
