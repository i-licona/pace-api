using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackCompletionConcurrencyTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Twenty_matching_completions_converge_and_old_batch_replay_stays_read_only()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var prefix = $"/api/v1/activities/{data.Activity.Start.ActivityId}";
        var batch = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } };
        using var uploaded = await client.PostAsJsonAsync(prefix + "/track-points/batches", batch, ct);
        Assert.Equal(200, (int)uploaded.StatusCode);
        var manifest = new { completionOperationId = Guid.NewGuid(), expectedPointCount = 1, lastSequenceNumber = 1 };
        var replies = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => client.PostAsJsonAsync(prefix + "/track/complete", manifest, ct)));
        try
        {
            Assert.All(replies, reply => Assert.Equal(200, (int)reply.StatusCode));
            Assert.Single(replies, reply => reply.Headers.GetValues("Idempotency-Replayed").Single() == "false");
            var summaries = await Task.WhenAll(replies.Select(reply => reply.Content.ReadAsStringAsync(ct)));
            Assert.Single(summaries.Distinct());
            using var replay = await client.PostAsJsonAsync(prefix + "/track-points/batches", batch, ct);
            Assert.Equal(200, (int)replay.StatusCode);
            Assert.Equal("true", Assert.Single(replay.Headers.GetValues("Idempotency-Replayed")));
            using var newBatch = await client.PostAsJsonAsync(prefix + "/track-points/batches", new { batchId = Guid.NewGuid(), batch.points }, ct);
            await ProblemContractAssertions.AssertProblem(newBatch, 409, "track_upload_already_completed");
        }
        finally { foreach (var reply in replies) reply.Dispose(); }
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Completion_survives_before_or_after_real_commit_interruption(bool afterCommit)
    {
        var ct = TestContext.Current.CancellationToken;
        var fault = new TrackingFaultInterceptor(afterCommit);
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            configureServices: services => services.AddDbContextFactory<PaceDbContext>(o => o.AddInterceptors(fault)));
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var manifest = new { completionOperationId = Guid.NewGuid(), expectedPointCount = 0, lastSequenceNumber = 0 };
        var activity = data.Activity.Start.ActivityId;
        var url = $"/api/v1/activities/{activity}/track/complete";
        fault.Arm();
        using var interrupted = await client.PostAsJsonAsync(url, manifest, ct);
        if (!afterCommit) await ProblemContractAssertions.AssertProblem(interrupted, 503, "service_unavailable");
        else Assert.Contains((int)interrupted.StatusCode, new[] { 200, 503 });
        using var restarted = new PaceApiFactory(postgres.ConnectionString);
        using var retryClient = data.Client(restarted);
        using var retry = await retryClient.PostAsJsonAsync(url, manifest, ct);
        Assert.Equal(200, (int)retry.StatusCode);
        Assert.Equal(afterCommit ? "true" : "false", Assert.Single(retry.Headers.GetValues("Idempotency-Replayed")));
        await using var scope = restarted.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        var root = await db.TrackUploads.AsNoTracking().SingleAsync(x => x.ActivityId == activity, ct);
        Assert.Equal("Completed", root.Status);
        Assert.Equal(manifest.completionOperationId, root.CompletionOperationId);
        Assert.False(await db.TrackPoints.AnyAsync(x => x.ActivityId == activity, ct));
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(restarted));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Completion_and_insertion_share_one_serialization_boundary(bool batchFirst)
    {
        var ct = TestContext.Current.CancellationToken;
        var barrier = new RootSaveGate();
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            configureServices: services => services.AddDbContextFactory<PaceDbContext>(o => o.AddInterceptors(barrier)));
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var prefix = $"/api/v1/activities/{activity}";
        using var initial = await client.PostAsJsonAsync(prefix + "/track-points/batches", new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } }, ct);
        Assert.Equal(200, (int)initial.StatusCode);
        var manifest = new { completionOperationId = Guid.NewGuid(), expectedPointCount = batchFirst ? 2 : 1, lastSequenceNumber = batchFirst ? 2 : 1 };
        var batch = new { batchId = Guid.NewGuid(), points = new[] { data.Point(2) } };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(20));
        barrier.Arm();
        var first = batchFirst ? client.PostAsJsonAsync(prefix + "/track-points/batches", batch, deadline.Token)
            : client.PostAsJsonAsync(prefix + "/track/complete", manifest, deadline.Token);
        await barrier.Gate.WaitUntilReachedAsync(deadline.Token);
        var second = batchFirst ? client.PostAsJsonAsync(prefix + "/track/complete", manifest, deadline.Token)
            : client.PostAsJsonAsync(prefix + "/track-points/batches", batch, deadline.Token);
        try { await barrier.SecondLock.Task.WaitAsync(deadline.Token); }
        finally { barrier.Gate.Release(); }
        using var firstReply = await first; using var secondReply = await second;
        Assert.Equal(200, (int)firstReply.StatusCode);
        if (batchFirst) Assert.Equal(200, (int)secondReply.StatusCode);
        else await ProblemContractAssertions.AssertProblem(secondReply, 409, "track_upload_already_completed");
        await using var scope = factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        var root = await db.TrackUploads.AsNoTracking().SingleAsync(x => x.ActivityId == activity, ct);
        Assert.Equal("Completed", root.Status); Assert.Equal(batchFirst ? 2 : 1, root.ReceivedPointCount);
        Assert.Equal(root.ReceivedPointCount, await db.TrackPoints.LongCountAsync(x => x.ActivityId == activity, ct));
    }
    private sealed class RootSaveGate : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor
    {
        private int state;
        public TrackingRaceGate Gate { get; } = new();
        public TaskCompletionSource SecondLock { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Arm() => Interlocked.Exchange(ref state, 1);
        public override async ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(
            System.Data.Common.DbCommand command, Microsoft.EntityFrameworkCore.Diagnostics.CommandEventData data,
            Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken ct = default)
        {
            if (Volatile.Read(ref state) == 2 && command.CommandText.Contains("FOR UPDATE", StringComparison.Ordinal)) SecondLock.TrySetResult();
            if (command.CommandText.Contains("UPDATE tracking.track_uploads", StringComparison.Ordinal) && Interlocked.CompareExchange(ref state, 2, 1) == 1)
                await Gate.PauseAsync(ct);
            return result;
        }
    }

}
