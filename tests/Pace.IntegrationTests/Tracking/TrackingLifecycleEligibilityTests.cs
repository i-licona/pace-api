using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackingLifecycleEligibilityTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("InProgress", true)]
    [InlineData("Paused", true)]
    [InlineData("Processing", true)]
    [InlineData("Discarded", false)]
    [InlineData("Completed", false)]
    public async Task Ingestion_and_completion_follow_distinct_lifecycle_admission_without_mutating_activity(string state, bool accepts)
    {
        var ct = TestContext.Current.CancellationToken; using var factory = new PaceApiFactory(postgres.ConnectionString);
        var owner = await ActivityTestData.RegisterAsync(factory, ct); using var client = owner.Client(factory);
        var id = Guid.NewGuid(); var at = Pace.IntegrationTests.Activities.StartActivityEndpointTests.Now().AddHours(-4);
        using var start = await client.PostAsJsonAsync("/api/v1/activities", new { activityId = id, operationId = Guid.NewGuid(), sequenceNumber = 1, startedAtUtc = at }, ct); Assert.Equal(201, (int)start.StatusCode);
        if (state != "InProgress")
        {
            var action = state == "Paused" ? "pause" : state == "Discarded" ? "discard" : "finish";
            using var changed = await Pace.IntegrationTests.Activities.ActivityLifecycleEndpointTests.Change(client, id, action, 2, at.AddMinutes(3));
            Assert.Equal(action == "finish" ? 202 : 200, (int)changed.StatusCode);
        }
        await using var scope = factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        if (state == "Completed") await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE activities.running_activities SET status='Completed' WHERE id={id}", ct);
        var original = await ActivityProcessingTestData.CaptureAsync(factory, id); var operation = Guid.NewGuid();
        using var batch = await client.PostAsJsonAsync($"/api/v1/activities/{id}/track-points/batches", new { batchId = operation, points = new[] { new TrackingPointInput(1, 19, -99, at.AddMinutes(state == "Paused" ? 4 : 2)) } }, ct);
        if (accepts) Assert.Equal(200, (int)batch.StatusCode); else await ProblemContractAssertions.AssertProblem(batch, 409, "invalid_activity_state");
        using var completion = await client.PostAsJsonAsync($"/api/v1/activities/{id}/track/complete", new { completionOperationId = operation, expectedPointCount = accepts ? 1 : 0, lastSequenceNumber = accepts ? 1 : 0 }, ct);
        if (state == "Processing") Assert.Equal(200, (int)completion.StatusCode); else await ProblemContractAssertions.AssertProblem(completion, 409, "invalid_activity_state");
        Assert.Equal(original, await ActivityProcessingTestData.CaptureAsync(factory, id));
        if (!accepts) Assert.False(await db.TrackUploads.AnyAsync(x => x.ActivityId == id, ct));
    }

    [Fact]
    public async Task Unsupported_media_and_ordinary_method_status_share_safe_problem_details_and_headers()
    {
        var ct = TestContext.Current.CancellationToken; using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct); using var client = data.Client(factory);
        var prefix = $"/api/v1/activities/{data.Activity.Start.ActivityId}";
        var body = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } };
        using var media = await client.PostAsync(prefix + "/track-points/batches", new StringContent(System.Text.Json.JsonSerializer.Serialize(body), System.Text.Encoding.UTF8, "text/plain"), ct);
        await ProblemContractAssertions.AssertProblem(media, 415, "unsupported_media_type");
        using var retry = await client.PostAsJsonAsync(prefix + "/track-points/batches", body, ct); Assert.Equal(200, (int)retry.StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Put, prefix + "/track/complete"); using var method = await client.SendAsync(request, ct);
        await ProblemContractAssertions.AssertProblem(method, 405, "method_not_allowed"); Assert.Contains("POST", method.Content.Headers.Allow);
    }
}
