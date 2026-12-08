using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Application.Tracking;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackSpatialPersistenceTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Hundred_point_geographic_batch_round_trips_and_overlaps_preserve_first_provenance()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var batch = Guid.NewGuid();
        var points = Enumerable.Range(1, 100).Select(n => data.Point(n) with
        {
            Latitude = n == 1 ? -90 : n == 2 ? 90 : 19.4326077,
            Longitude = n == 1 ? -180 : n == 2 ? 180 : -99.133208,
            AltitudeMeters = -100, AccuracyMeters = 999, HeadingDegrees = 359.999
        }).ToArray();
        var url = $"/api/v1/activities/{activity}/track-points/batches";
        using var first = await client.PostAsJsonAsync(url, new { batchId = batch, points }, ct);
        Assert.Equal(200, (int)first.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var contexts = scope.ServiceProvider.GetRequiredService<IDbContextFactory<PaceDbContext>>();
        await using var db = await contexts.CreateDbContextAsync(ct);
        var stored = await db.TrackPoints.AsNoTracking().Where(x => x.ActivityId == activity).OrderBy(x => x.SequenceNumber).ToArrayAsync(ct);
        Assert.Equal(100, stored.Length);
        for (var i = 0; i < stored.Length; i++)
        {
            Assert.Equal(points[i].Longitude, stored[i].Location.X);
            Assert.Equal(points[i].Latitude, stored[i].Location.Y);
            Assert.Equal(4326, stored[i].Location.SRID);
            Assert.Equal(-100, stored[i].AltitudeMeters);
            Assert.Equal(999, stored[i].AccuracyMeters);
            Assert.Equal(points[i].RecordedAtUtc, stored[i].RecordedAtUtc);
            Assert.Equal(batch, stored[i].FirstBatchId);
        }
        var dimensions = await db.Database.SqlQuery<int>($"SELECT ST_NDims(location) AS \"Value\" FROM tracking.track_points WHERE activity_id = {activity} AND sequence_number = 1").SingleAsync(ct);
        Assert.Equal(2, dimensions);
        var original = await db.TrackUploads.AsNoTracking().SingleAsync(x => x.ActivityId == activity, ct);
        using var overlap = await client.PostAsJsonAsync(url, new { batchId = Guid.NewGuid(), points = points.Reverse() }, ct);
        Assert.Equal(200, (int)overlap.StatusCode);
        var next = await db.TrackUploads.AsNoTracking().SingleAsync(x => x.ActivityId == activity, ct);
        Assert.Equal(100, next.ReceivedPointCount);
        Assert.Equal(100, next.HighestReceivedSequence);
        Assert.NotEqual(original.Version, next.Version);
        Assert.Equal(100, await db.TrackPoints.CountAsync(x => x.ActivityId == activity, ct));
        Assert.Equal(200, await db.TrackBatchPoints.CountAsync(x => x.ActivityId == activity, ct));
        Assert.All(await db.TrackPoints.AsNoTracking().Where(x => x.ActivityId == activity).ToArrayAsync(ct), x => Assert.Equal(batch, x.FirstBatchId));
        using var replay = await client.PostAsJsonAsync(url, new { batchId = batch, points }, ct);
        Assert.Equal(200, (int)replay.StatusCode);
        var final = await db.TrackUploads.AsNoTracking().SingleAsync(x => x.ActivityId == activity, ct);
        Assert.Equal(next.Version, final.Version);
        Assert.Equal(next.LastReceivedAtUtc, final.LastReceivedAtUtc);
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Explicit_retry_after_before_or_after_actual_commit_has_one_durable_batch(bool afterCommit)
    {
        var ct = TestContext.Current.CancellationToken;
        var fault = new TrackingFaultInterceptor(afterCommit);
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            configureServices: s => s.AddDbContextFactory<PaceDbContext>(o => o.AddInterceptors(fault)));
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var batch = Guid.NewGuid();
        var body = new { batchId = batch, points = new[] { data.Point(1) } };
        var activity = data.Activity.Start.ActivityId;
        var url = $"/api/v1/activities/{activity}/track-points/batches";
        fault.Arm();
        using var interrupted = await client.PostAsJsonAsync(url, body, ct);
        if (!afterCommit) await ProblemContractAssertions.AssertProblem(interrupted, 503, "service_unavailable");
        else Assert.Contains((int)interrupted.StatusCode, new[] { 200, 503 });
        using var nextHost = new PaceApiFactory(postgres.ConnectionString);
        using var retryClient = data.Client(nextHost);
        using var retry = await retryClient.PostAsJsonAsync(url, body, ct);
        Assert.Equal(200, (int)retry.StatusCode);
        Assert.Equal(afterCommit ? "true" : "false", Assert.Single(retry.Headers.GetValues("Idempotency-Replayed")));
        await using var scope = nextHost.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.Equal(1, await db.TrackBatches.CountAsync(x => x.ActivityId == activity, ct));
        Assert.Equal(1, await db.TrackPoints.CountAsync(x => x.ActivityId == activity, ct));
        Assert.Equal(1, await db.TrackBatchPoints.CountAsync(x => x.ActivityId == activity, ct));
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(nextHost));
    }
}
