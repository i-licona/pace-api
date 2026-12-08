using System.Net.Http.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackingLimitsTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Mutation_rate_rejection_preserves_retry_after_and_does_not_reserve_the_batch_key()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString, settings: new Dictionary<string,string?> { ["RateLimiting:TrackingMutationPermits"] = "1" });
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct); using var client = data.Client(factory);
        var prefix = $"/api/v1/activities/{data.Activity.Start.ActivityId}";
        using var first = await client.PostAsJsonAsync(prefix + "/track-points/batches", new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } }, ct);
        Assert.Equal(200, (int)first.StatusCode);
        var body = new { batchId = Guid.NewGuid(), points = new[] { data.Point(2) } };
        using var limited = await client.PostAsJsonAsync(prefix + "/track-points/batches", body, ct);
        await ProblemContractAssertions.AssertProblem(limited, 429, "rate_limit_exceeded"); Assert.True(limited.Headers.Contains("Retry-After"));
        using var read = await client.GetAsync(prefix + "/track/sync-status", ct); Assert.Equal(200, (int)read.StatusCode);
        using var restarted = new PaceApiFactory(postgres.ConnectionString); using var retryClient = data.Client(restarted);
        using var retry = await retryClient.PostAsJsonAsync(prefix + "/track-points/batches", body, ct); Assert.Equal(200, (int)retry.StatusCode);
        Assert.Equal("false", Assert.Single(retry.Headers.GetValues("Idempotency-Replayed")));
    }
}
