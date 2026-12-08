using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Domain.Activities;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityProcessingPolicyTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Old_outcomes_replay_on_a_new_host_while_a_newer_run_is_active_and_foreign_targets_remain_private()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        var pending = await ActivityProcessingTestData.CreateAsync(factory, client, true);
        var next = await ActivityLifecycleEndpointTests.Start(factory, client, owner);
        var current = await ActivityProcessingTestData.CaptureAsync(factory, next.Id);
        using var otherHost = new PaceApiFactory(postgres.ConnectionString);
        using var retry = owner.Client(otherHost);
        using var startReplay = await retry.PostAsJsonAsync("/api/v1/activities", pending.Start, ct);
        Assert.Equal(200, (int)startReplay.StatusCode);
        Assert.Equal(pending.StartJson, await startReplay.Content.ReadAsStringAsync(ct));
        using var finishReplay = await ActivityLifecycleEndpointTests.Change(retry, pending.Start.ActivityId, "finish",
            pending.FinishSequence, pending.FinishedAtUtc, pending.FinishOperationId);
        Assert.Equal(202, (int)finishReplay.StatusCode);
        Assert.Equal("true", Assert.Single(finishReplay.Headers.GetValues("Idempotency-Replayed")));
        Assert.Equal(pending.FinishJson, await finishReplay.Content.ReadAsStringAsync(ct));
        using var changed = await ActivityLifecycleEndpointTests.Change(retry, pending.Start.ActivityId, "finish",
            pending.FinishSequence, pending.FinishedAtUtc.AddMinutes(1), pending.FinishOperationId);
        await ProblemContractAssertions.AssertProblem(changed, 409, "idempotency_conflict");

        var outsider = await ActivityTestData.RegisterAsync(otherHost, ct);
        using var foreign = outsider.Client(otherHost);
        // Same operation UUID is independent in another local identity's scope.
        var independent = pending.Start with { ActivityId = Guid.NewGuid() };
        using var accepted = await foreign.PostAsJsonAsync("/api/v1/activities", independent, ct);
        Assert.Equal(201, (int)accepted.StatusCode);
        foreach (var action in new[] { "pause", "resume", "finish", "discard" })
        {
            using var hidden = await ActivityLifecycleEndpointTests.Change(foreign, pending.Start.ActivityId, action,
                2, pending.FinishedAtUtc, independent.OperationId);
            await ProblemContractAssertions.AssertProblem(hidden, 404, "activity_not_found");
        }
        Assert.Equal(pending.Persisted, await ActivityProcessingTestData.CaptureAsync(otherHost, pending.Start.ActivityId));
        Assert.Equal(current, await ActivityProcessingTestData.CaptureAsync(otherHost, next.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Discard_closes_only_the_new_run_and_releases_its_slot_while_preserving_processing(bool paused)
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        var old = await ActivityProcessingTestData.CreateAsync(factory, client);
        var run = await ActivityLifecycleEndpointTests.Start(factory, client, owner);
        if (paused)
        {
            using var pause = await ActivityLifecycleEndpointTests.Change(client, run.Id, "pause", 2, run.Start.AddMinutes(5));
            Assert.Equal(200, (int)pause.StatusCode);
        }
        var operation = Guid.NewGuid();
        using var discarded = await ActivityLifecycleEndpointTests.Change(client, run.Id, "discard", paused ? 3 : 2, run.Start.AddMinutes(10), operation);
        Assert.Equal(200, (int)discarded.StatusCode);
        var frozen = await ActivityProcessingTestData.CaptureAsync(factory, run.Id);
        using var next = await client.PostAsJsonAsync("/api/v1/activities", new ActivityStartInput(Guid.NewGuid(), Guid.NewGuid(), 1, run.Start), ct);
        Assert.Equal(201, (int)next.StatusCode);
        using var replay = await ActivityLifecycleEndpointTests.Change(client, run.Id, "discard", paused ? 3 : 2, run.Start.AddMinutes(10), operation);
        Assert.Equal(await discarded.Content.ReadAsStringAsync(ct), await replay.Content.ReadAsStringAsync(ct));
        Assert.Equal(frozen, await ActivityProcessingTestData.CaptureAsync(factory, run.Id));
        Assert.Equal(old.Persisted, await ActivityProcessingTestData.CaptureAsync(factory, old.Start.ActivityId));
    }
    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    public async Task Processing_history_allows_one_active_run_without_changing_accepted_facts(int pendingCount, bool paused)
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        var pending = new List<ActivityProcessingTestData>();
        for (var i = 0; i < pendingCount; i++)
            pending.Add(await ActivityProcessingTestData.CreateAsync(factory, client, paused));

        // Timelines of different runs are independent, including historical offline times.
        var input = new ActivityStartInput(Guid.NewGuid(), Guid.NewGuid(), 1, pending[0].Start.StartedAtUtc.AddHours(-1));
        using var created = await client.PostAsJsonAsync("/api/v1/activities", input, ct);
        Assert.Equal(201, (int)created.StatusCode);
        using var replay = await client.PostAsJsonAsync("/api/v1/activities", input, ct);
        Assert.Equal(200, (int)replay.StatusCode);
        Assert.Equal("true", Assert.Single(replay.Headers.GetValues("Idempotency-Replayed")));
        if (paused)
        {
            using var pause = await ActivityLifecycleEndpointTests.Change(client, input.ActivityId, "pause", 2, input.StartedAtUtc.AddMinutes(1));
            Assert.Equal(200, (int)pause.StatusCode);
        }
        var rejectedId = Guid.NewGuid();
        var rejectedOperation = Guid.NewGuid();
        using var rejected = await client.PostAsJsonAsync("/api/v1/activities",
            new ActivityStartInput(rejectedId, rejectedOperation, 1, input.StartedAtUtc), ct);
        await ProblemContractAssertions.AssertProblem(rejected, 409, "active_activity_exists");
        foreach (var old in pending)
            Assert.Equal(old.Persisted, await ActivityProcessingTestData.CaptureAsync(factory, old.Start.ActivityId));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.Equal(pendingCount, await db.RunningActivities.CountAsync(x => x.AthleteId == owner.AthleteId && x.Status == ActivityStatus.Processing, ct));
        Assert.Equal(1, await db.RunningActivities.CountAsync(x => x.AthleteId == owner.AthleteId && (x.Status == ActivityStatus.InProgress || x.Status == ActivityStatus.Paused), ct));
        Assert.False(await db.RunningActivities.AnyAsync(x => x.Id == rejectedId, ct));
        Assert.False(await db.ActivityOperations.AnyAsync(x => x.OperationId == rejectedOperation, ct));
    }
}
