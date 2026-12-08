using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class UploadTrackBatchTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Accepted_batch_replays_and_q1_recognizes_old_points_without_reinserting()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var url = $"/api/v1/activities/{data.Activity.Start.ActivityId}/track-points/batches";
        var id = Guid.NewGuid();
        var points = Enumerable.Range(1, 2).Select(n => data.Point(n)).ToArray();
        using var accepted = await client.PostAsJsonAsync(url, new { batchId = id, points }, ct);
        Assert.Equal(200, (int)accepted.StatusCode);
        var ack = await accepted.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(2, ack.GetProperty("acceptedPointCount").GetInt32());
        Assert.False(ack.GetProperty("alreadyProcessed").GetBoolean());
        using var replay = await client.PostAsJsonAsync(url, new { batchId = id, points = points.Reverse() }, ct);
        Assert.Equal(200, (int)replay.StatusCode);
        Assert.Equal("true", Assert.Single(replay.Headers.GetValues("Idempotency-Replayed")));
        var overlap = Enumerable.Range(1, 5).Select(n => data.Point(n)).ToArray();
        using var recognized = await client.PostAsJsonAsync(url, new { batchId = Guid.NewGuid(), points = overlap }, ct);
        Assert.Equal(200, (int)recognized.StatusCode);
        Assert.Equal(5, (await recognized.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("acceptedPointCount").GetInt32());
        await using var scope = factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.Equal(5, await db.TrackPoints.CountAsync(x => x.ActivityId == data.Activity.Start.ActivityId, ct));
        Assert.Equal(7, await db.TrackBatchPoints.CountAsync(x => x.ActivityId == data.Activity.Start.ActivityId, ct));
        Assert.Equal(5, (await db.TrackUploads.AsNoTracking().SingleAsync(x => x.ActivityId == data.Activity.Start.ActivityId, ct)).ReceivedPointCount);
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }

    [Fact]
    public async Task Twenty_identical_first_batches_have_one_durable_effect()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var body = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } };
        var replies = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ =>
            client.PostAsJsonAsync($"/api/v1/activities/{activity}/track-points/batches", body, ct)));
        try
        {
            Assert.All(replies, response => Assert.Equal(200, (int)response.StatusCode));
            Assert.Single(replies, response => response.Headers.GetValues("Idempotency-Replayed").Single() == "false");
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
            Assert.Equal(1, await db.TrackBatches.CountAsync(x => x.ActivityId == activity, ct));
            Assert.Equal(1, await db.TrackPoints.CountAsync(x => x.ActivityId == activity, ct));
            Assert.Equal(1, await db.TrackBatchPoints.CountAsync(x => x.ActivityId == activity, ct));
        }
        finally { foreach (var response in replies) response.Dispose(); }
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }

    [Fact]
    public async Task A_conflicting_point_rejects_the_whole_new_batch()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var url = $"/api/v1/activities/{data.Activity.Start.ActivityId}/track-points/batches";
        using var first = await client.PostAsJsonAsync(url, new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } }, ct);
        Assert.Equal(200, (int)first.StatusCode);
        using var conflict = await client.PostAsJsonAsync(url, new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) with { Latitude = 20 }, data.Point(2) } }, ct);
        await ProblemContractAssertions.AssertProblem(conflict, 409, "track_point_conflict");
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }
}
