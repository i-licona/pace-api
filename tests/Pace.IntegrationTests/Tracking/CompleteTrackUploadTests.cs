using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class CompleteTrackUploadTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Explicit_empty_manifest_completes_once_without_fabricated_observations()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var body = new { completionOperationId = Guid.NewGuid(), expectedPointCount = 0, lastSequenceNumber = 0 };
        var url = $"/api/v1/activities/{activity}/track/complete";
        using var first = await client.PostAsJsonAsync(url, body, ct);
        Assert.Equal(200, (int)first.StatusCode);
        var summary = await first.Content.ReadAsStringAsync(ct);
        var json = JsonSerializer.Deserialize<JsonElement>(summary);
        Assert.Equal(4, json.EnumerateObject().Count());
        Assert.Equal("Completed", json.GetProperty("uploadStatus").GetString());
        Assert.Equal(0, json.GetProperty("receivedPointCount").GetInt64());
        using var secondHost = new PaceApiFactory(postgres.ConnectionString);
        using var retry = data.Client(secondHost);
        using var replay = await retry.PostAsJsonAsync(url, body, ct);
        Assert.Equal(200, (int)replay.StatusCode);
        Assert.Equal(summary, await replay.Content.ReadAsStringAsync(ct));
        Assert.Equal("true", Assert.Single(replay.Headers.GetValues("Idempotency-Replayed")));
        using var closed = await retry.PostAsJsonAsync(url, body, ct);
        Assert.Equal(200, (int)closed.StatusCode);
        using var changed = await retry.PostAsJsonAsync(url, new { completionOperationId = Guid.NewGuid(), expectedPointCount = 0, lastSequenceNumber = 0 }, ct);
        await ProblemContractAssertions.AssertProblem(changed, 409, "track_upload_already_completed");
        await using var scope = secondHost.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.False(await db.TrackPoints.AnyAsync(x => x.ActivityId == activity, ct));
        Assert.False(await db.TrackBatches.AnyAsync(x => x.ActivityId == activity, ct));
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(secondHost));
    }

    [Fact]
    public async Task Missing_manifest_data_has_safe_gap_feedback_and_rejected_identity_can_be_reused_after_repair()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        var prefix = $"/api/v1/activities/{activity}";
        using var accepted = await client.PostAsJsonAsync(prefix + "/track-points/batches",
            new { batchId = Guid.NewGuid(), points = new[] { data.Point(2) } }, ct);
        Assert.Equal(200, (int)accepted.StatusCode);
        var manifest = new { completionOperationId = Guid.NewGuid(), expectedPointCount = 3, lastSequenceNumber = 3 };
        using var incomplete = await client.PostAsJsonAsync(prefix + "/track/complete", manifest, ct);
        await ProblemContractAssertions.AssertProblem(incomplete, 409, "track_incomplete");
        var problem = await incomplete.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(1, problem.GetProperty("receivedPointCount").GetInt64());
        Assert.Equal(2, problem.GetProperty("missingSequenceRanges").GetArrayLength());
        Assert.Equal(1, problem.GetProperty("missingSequenceRanges")[0].GetProperty("from").GetInt64());
        Assert.Equal(3, problem.GetProperty("missingSequenceRanges")[1].GetProperty("to").GetInt64());
        using var repair = await client.PostAsJsonAsync(prefix + "/track-points/batches",
            new { batchId = Guid.NewGuid(), points = new[] { data.Point(1), data.Point(3) } }, ct);
        Assert.Equal(200, (int)repair.StatusCode);
        using var completed = await client.PostAsJsonAsync(prefix + "/track/complete", manifest, ct);
        Assert.Equal(200, (int)completed.StatusCode);
        using var extra = await client.PostAsJsonAsync(prefix + "/track-points/batches",
            new { batchId = Guid.NewGuid(), points = new[] { data.Point(4) } }, ct);
        await ProblemContractAssertions.AssertProblem(extra, 409, "track_upload_already_completed");
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }

    [Theory]
    [InlineData(-1, -1)]
    [InlineData(1, 2)]
    public async Task Invalid_manifest_is_semantic_validation_without_provisional_or_accepted_state(long expected, long last)
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct);
        using var client = data.Client(factory);
        var activity = data.Activity.Start.ActivityId;
        using var invalid = await client.PostAsJsonAsync($"/api/v1/activities/{activity}/track/complete",
            new { completionOperationId = Guid.NewGuid(), expectedPointCount = expected, lastSequenceNumber = last }, ct);
        await ProblemContractAssertions.AssertProblem(invalid, 422, "validation_error");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.False(await db.TrackUploads.AnyAsync(x => x.ActivityId == activity, ct));
    }
}
