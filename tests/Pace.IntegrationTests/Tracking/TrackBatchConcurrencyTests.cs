using System.Net.Http.Json;
using Npgsql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Application.Activities;
using Pace.Infrastructure.Activities;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackBatchConcurrencyTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("disjoint", 20, 20)]
    [InlineData("identical_point", 1, 20)]
    [InlineData("conflicting_point", 1, 1)]
    public async Task Independent_hosts_serialize_new_batch_identities_without_overwriting_observations(string kind, int pointCount, int batchCount)
    {
        var ct = TestContext.Current.CancellationToken;
        using var first = new PaceApiFactory(postgres.ConnectionString);
        using var second = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(first, ct);
        using var a = data.Client(first); using var b = data.Client(second);
        var activity = data.Activity.Start.ActivityId;
        var submissions = Enumerable.Range(1, 20).Select(n => new
        {
            batchId = Guid.NewGuid(), points = new[] { data.Point(kind == "disjoint" ? n : 1) with
                { Latitude = kind == "conflicting_point" ? 19 + n * 0.001 : 19.4326077 } }
        }).ToArray();
        var replies = await Task.WhenAll(submissions.Select((body, index) => (index % 2 == 0 ? a : b)
            .PostAsJsonAsync($"/api/v1/activities/{activity}/track-points/batches", body, ct)));
        try
        {
            Assert.Equal(batchCount, replies.Count(response => (int)response.StatusCode == 200));
            foreach (var rejected in replies.Where(response => (int)response.StatusCode != 200))
                await ProblemContractAssertions.AssertProblem(rejected, 409, "track_point_conflict");
            await using var scope = first.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
            Assert.Equal(pointCount, await db.TrackPoints.CountAsync(x => x.ActivityId == activity, ct));
            Assert.Equal(batchCount, await db.TrackBatches.CountAsync(x => x.ActivityId == activity, ct));
            Assert.Equal(kind == "disjoint" ? 20 : batchCount, await db.TrackBatchPoints.CountAsync(x => x.ActivityId == activity, ct));
            var root = await db.TrackUploads.AsNoTracking().SingleAsync(x => x.ActivityId == activity, ct);
            Assert.Equal(pointCount, root.ReceivedPointCount);
            Assert.Equal(pointCount, root.HighestReceivedSequence);
            Assert.False(await db.TrackMissingRanges.AnyAsync(x => x.ActivityId == activity, ct));
            if (kind != "disjoint")
            {
                var point = await db.TrackPoints.AsNoTracking().SingleAsync(x => x.ActivityId == activity, ct);
                var accepted = await db.TrackBatches.AsNoTracking().SingleAsync(x => x.ActivityId == activity && x.BatchId == point.FirstBatchId, ct);
                Assert.Equal(accepted.ReceivedAtUtc, point.ReceivedAtUtc);
                if (kind == "conflicting_point")
                {
                    var winner = Array.FindIndex(replies, response => (int)response.StatusCode == 200);
                    Assert.Equal(submissions[winner].points[0].Latitude, point.Location.Y);
                }
            }
        }
        finally { foreach (var response in replies) response.Dispose(); }
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(second));
    }

    [Fact]
    public async Task Terminal_transition_before_the_owned_lock_rejects_the_batch_without_provisional_state()
    {
        var ct = TestContext.Current.CancellationToken;
        var gate = new TrackingRaceGate();
        using var factory = new PaceApiFactory(postgres.ConnectionString, configureServices: services =>
            services.AddScoped<IActivityTrackingAccess>(provider => new GatedAccess(
                new EfActivityTrackingAccess(provider.GetRequiredService<TrackingOperationContext>()), gate)));
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        var id = Guid.NewGuid();
        var at = Pace.IntegrationTests.Activities.StartActivityEndpointTests.Now().AddHours(-4);
        using var start = await client.PostAsJsonAsync("/api/v1/activities", new { activityId = id, operationId = Guid.NewGuid(), sequenceNumber = 1, startedAtUtc = at }, ct);
        Assert.Equal(201, (int)start.StatusCode);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        var writing = client.PostAsJsonAsync($"/api/v1/activities/{id}/track-points/batches",
            new { batchId = Guid.NewGuid(), points = new[] { new TrackingPointInput(1, 19, -99, at.AddSeconds(30)) } }, deadline.Token);
        await gate.WaitUntilReachedAsync(deadline.Token);
        try
        {
            using var discarded = await Pace.IntegrationTests.Activities.ActivityLifecycleEndpointTests.Change(client, id, "discard", 2, at.AddMinutes(1));
            Assert.Equal(200, (int)discarded.StatusCode);
        }
        finally { gate.Release(); }
        using var rejected = await writing;
        await ProblemContractAssertions.AssertProblem(rejected, 409, "invalid_activity_state");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.False(await db.TrackUploads.AnyAsync(x => x.ActivityId == id, ct));
        Assert.False(await db.TrackBatches.AnyAsync(x => x.ActivityId == id, ct));
    }

    [Fact]
    public async Task Losing_the_actual_guard_connection_aborts_the_same_write_transaction()
    {
        var ct = TestContext.Current.CancellationToken;
        var kill = new KillOnce();
        using var factory = new PaceApiFactory(postgres.ConnectionString, configureServices: services =>
            services.AddScoped<IActivityTrackingAccess>(provider => new ConnectionLossAccess(
                new EfActivityTrackingAccess(provider.GetRequiredService<TrackingOperationContext>()),
                provider.GetRequiredService<TrackingOperationContext>(), kill, postgres.ConnectionString)));
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var body = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } };
        var url = $"/api/v1/activities/{activity}/track-points/batches";
        using var lost = await client.PostAsJsonAsync(url, body, ct);
        await ProblemContractAssertions.AssertProblem(lost, 503, "service_unavailable");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.False(await db.TrackUploads.AnyAsync(x => x.ActivityId == activity, ct));
        using var retry = await client.PostAsJsonAsync(url, body, ct);
        Assert.Equal(200, (int)retry.StatusCode);
        Assert.Equal("false", Assert.Single(retry.Headers.GetValues("Idempotency-Replayed")));
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }

    private sealed class KillOnce { public int Armed = 1; }
    private sealed class ConnectionLossAccess(IActivityTrackingAccess inner, TrackingOperationContext scope,
        KillOnce once, string connectionString) : IActivityTrackingAccess
    {
        public async Task<Pace.Application.Common.Result<ActivityTrackingSnapshot>> LockOwnedForTrackingAsync(Guid owner, Guid activity, CancellationToken ct)
        {
            var result = await inner.LockOwnedForTrackingAsync(owner, activity, ct);
            if (result.IsSuccess && Interlocked.Exchange(ref once.Armed, 0) == 1)
            {
                var db = scope.Require(owner, activity, true);
                var pid = ((NpgsqlConnection)db.Database.GetDbConnection()).ProcessID;
                await using var killer = new NpgsqlConnection(connectionString);
                await killer.OpenAsync(ct);
                await using var command = new NpgsqlCommand("SELECT pg_terminate_backend(@pid, 1000)", killer);
                command.Parameters.AddWithValue("pid", pid);
                Assert.True((bool)(await command.ExecuteScalarAsync(ct))!);
                await db.Database.ExecuteSqlRawAsync("SELECT 1", ct);
                Assert.Fail("The terminated transaction must not continue on another connection.");
            }
            return result;
        }
        public Task<Pace.Application.Common.Result<ActivityTrackingSnapshot>> ReadOwnedForTrackingAsync(Guid owner, Guid activity, CancellationToken ct) =>
            inner.ReadOwnedForTrackingAsync(owner, activity, ct);
    }

    private sealed class GatedAccess(IActivityTrackingAccess inner, TrackingRaceGate gate) : IActivityTrackingAccess
    {
        public async Task<Pace.Application.Common.Result<ActivityTrackingSnapshot>> LockOwnedForTrackingAsync(Guid owner, Guid activity, CancellationToken ct)
        { await gate.PauseAsync(ct); return await inner.LockOwnedForTrackingAsync(owner, activity, ct); }
        public Task<Pace.Application.Common.Result<ActivityTrackingSnapshot>> ReadOwnedForTrackingAsync(Guid owner, Guid activity, CancellationToken ct) =>
            inner.ReadOwnedForTrackingAsync(owner, activity, ct);
    }
}
