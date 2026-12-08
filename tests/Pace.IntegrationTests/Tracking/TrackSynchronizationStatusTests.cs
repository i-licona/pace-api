using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackSynchronizationStatusTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Untouched_owned_activity_has_logical_receiving_progress_without_a_write()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        using var response = await client.GetAsync($"/api/v1/activities/{data.Activity.Start.ActivityId}/track/sync-status", ct);
        Assert.Equal(200, (int)response.StatusCode);
        var status = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("Receiving", status.GetProperty("uploadStatus").GetString());
        Assert.Equal(0, status.GetProperty("receivedPointCount").GetInt64());
        Assert.Equal(0, status.GetProperty("highestReceivedSequence").GetInt64());
        Assert.Empty(status.GetProperty("missingSequenceRanges").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, status.GetProperty("completedAtUtc").ValueKind);
        Assert.Equal(JsonValueKind.Null, status.GetProperty("lastReceivedAtUtc").ValueKind);
        Assert.True(status.GetProperty("classificationReference").GetProperty("isFinal").GetBoolean());
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.False(await db.TrackUploads.AnyAsync(x => x.ActivityId == data.Activity.Start.ActivityId, ct));
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }

    [Fact]
    public async Task Reverse_batches_repair_the_initial_gap_without_resending_the_route()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var newer = await Pace.IntegrationTests.Activities.ActivityLifecycleEndpointTests.Start(factory, client, data.Owner);
        var newerFacts = await ActivityProcessingTestData.CaptureAsync(factory, newer.Id);
        var prefix = $"/api/v1/activities/{activity}";
        for (var batch = 9; batch >= 0; batch--)
        {
            using var accepted = await client.PostAsJsonAsync(prefix + "/track-points/batches",
                new { batchId = Guid.NewGuid(), points = Enumerable.Range(batch * 100 + 1, 100).Select(n => data.Point(n)) }, ct);
            Assert.Equal(200, (int)accepted.StatusCode);
            var status = await client.GetFromJsonAsync<JsonElement>(prefix + "/track/sync-status", ct);
            Assert.Equal((10 - batch) * 100, status.GetProperty("receivedPointCount").GetInt64());
            Assert.Equal(1000, status.GetProperty("highestReceivedSequence").GetInt64());
            var gaps = status.GetProperty("missingSequenceRanges");
            if (batch == 0) Assert.Empty(gaps.EnumerateArray());
            else
            {
                Assert.Equal(1, gaps.GetArrayLength());
                Assert.Equal(1, gaps[0].GetProperty("from").GetInt64());
                Assert.Equal(batch * 100, gaps[0].GetProperty("to").GetInt64());
            }
        }
        using var restarted = new PaceApiFactory(postgres.ConnectionString);
        using var other = data.Client(restarted);
        var retained = await other.GetFromJsonAsync<JsonElement>(prefix + "/track/sync-status", ct);
        Assert.Equal(1000, retained.GetProperty("receivedPointCount").GetInt64());
        Assert.Equal("Receiving", retained.GetProperty("uploadStatus").GetString());
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(restarted));
        Assert.Equal(newerFacts, await ActivityProcessingTestData.CaptureAsync(restarted, newer.Id));
    }

    [Fact]
    public async Task More_than_a_hundred_ranges_are_capped_and_later_repair_reveals_the_rest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var prefix = $"/api/v1/activities/{data.Activity.Start.ActivityId}";
        foreach (var subset in Enumerable.Range(0, 201).Select(n => data.Point(n * 2 + 1)).Chunk(100))
        {
            using var accepted = await client.PostAsJsonAsync(prefix + "/track-points/batches", new { batchId = Guid.NewGuid(), points = subset }, ct);
            Assert.Equal(200, (int)accepted.StatusCode);
        }
        var first = await client.GetFromJsonAsync<JsonElement>(prefix + "/track/sync-status", ct);
        Assert.Equal(100, first.GetProperty("missingSequenceRanges").GetArrayLength());
        Assert.True(first.GetProperty("missingRangesTruncated").GetBoolean());
        Assert.Equal(2, first.GetProperty("missingSequenceRanges")[0].GetProperty("from").GetInt64());
        using var repair = await client.PostAsJsonAsync(prefix + "/track-points/batches",
            new { batchId = Guid.NewGuid(), points = Enumerable.Range(1, 100).Select(n => data.Point(n * 2)) }, ct);
        Assert.Equal(200, (int)repair.StatusCode);
        var next = await client.GetFromJsonAsync<JsonElement>(prefix + "/track/sync-status", ct);
        Assert.Equal(100, next.GetProperty("missingSequenceRanges").GetArrayLength());
        Assert.False(next.GetProperty("missingRangesTruncated").GetBoolean());
        Assert.Equal(202, next.GetProperty("missingSequenceRanges")[0].GetProperty("from").GetInt64());
    }
    [Fact]
    public async Task Status_uses_one_snapshot_across_concurrent_finish_and_point_upload()
    {
        var ct = TestContext.Current.CancellationToken;
        var barrier = new TrackingReadGateInterceptor();
        using var factory = new PaceApiFactory(postgres.ConnectionString,
            configureServices: services => services.AddDbContextFactory<PaceDbContext>(options => options.AddInterceptors(barrier)));
        var owner = await ActivityTestData.RegisterAsync(factory, ct);
        using var client = owner.Client(factory);
        var activity = Guid.NewGuid();
        var start = Pace.IntegrationTests.Activities.StartActivityEndpointTests.Now().AddHours(-4);
        var prefix = $"/api/v1/activities/{activity}";
        using var created = await client.PostAsJsonAsync("/api/v1/activities",
            new { activityId = activity, operationId = Guid.NewGuid(), sequenceNumber = 1, startedAtUtc = start }, ct);
        Assert.Equal(201, (int)created.StatusCode);
        using var first = await client.PostAsJsonAsync(prefix + "/track-points/batches",
            new { batchId = Guid.NewGuid(), points = new[] { new TrackingPointInput(1, 19, -99, start.AddSeconds(30)) } }, ct);
        Assert.Equal(200, (int)first.StatusCode);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        barrier.Arm();
        var reading = client.GetAsync(prefix + "/track/sync-status", deadline.Token);
        await barrier.Gate.WaitUntilReachedAsync(deadline.Token);
        try
        {
            using var finish = await Pace.IntegrationTests.Activities.ActivityLifecycleEndpointTests.Change(client,
                activity, "finish", 2, start.AddMinutes(1));
            Assert.Equal(202, (int)finish.StatusCode);
            using var second = await client.PostAsJsonAsync(prefix + "/track-points/batches",
                new { batchId = Guid.NewGuid(), points = new[] { new TrackingPointInput(2, 19, -99, start.AddSeconds(40)) } }, deadline.Token);
            Assert.Equal(200, (int)second.StatusCode);
        }
        finally { barrier.Gate.Release(); }
        using var snapshot = await reading;
        Assert.Equal(200, (int)snapshot.StatusCode);
        var old = await snapshot.Content.ReadFromJsonAsync<JsonElement>(deadline.Token);
        Assert.Equal(1, old.GetProperty("receivedPointCount").GetInt64());
        Assert.False(old.GetProperty("classificationReference").GetProperty("isFinal").GetBoolean());
        Assert.Equal(JsonValueKind.Null, old.GetProperty("classificationReference").GetProperty("finishedAtUtc").ValueKind);
        var current = await client.GetFromJsonAsync<JsonElement>(prefix + "/track/sync-status", deadline.Token);
        Assert.Equal(2, current.GetProperty("receivedPointCount").GetInt64());
        Assert.True(current.GetProperty("classificationReference").GetProperty("isFinal").GetBoolean());
    }

    [Fact]
    public async Task Sparse_Int64_max_has_one_bounded_missing_range()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var prefix = $"/api/v1/activities/{data.Activity.Start.ActivityId}";
        using var upload = await client.PostAsJsonAsync(prefix + "/track-points/batches",
            new { batchId = Guid.NewGuid(), points = new[] { data.Point(long.MaxValue) } }, ct);
        Assert.Equal(200, (int)upload.StatusCode);
        var status = await client.GetFromJsonAsync<JsonElement>(prefix + "/track/sync-status", ct);
        Assert.Equal(1, status.GetProperty("receivedPointCount").GetInt64());
        Assert.Equal(long.MaxValue, status.GetProperty("highestReceivedSequence").GetInt64());
        Assert.Equal(1, status.GetProperty("missingSequenceRanges").GetArrayLength());
        Assert.Equal(long.MaxValue - 1, status.GetProperty("missingSequenceRanges")[0].GetProperty("to").GetInt64());
    }

}
