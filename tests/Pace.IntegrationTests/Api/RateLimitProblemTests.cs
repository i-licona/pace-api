using System.Net.Http.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Api;

public sealed class RateLimitProblemTests
{
    [Fact]
    public async Task Exhausted_limiter_returns_problem_and_retry_header_without_affecting_health()
    {
        using var factory = new PaceApiFactory(registrationLimit: 1); using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Oidc.Token());
        using var first = await client.PostAsJsonAsync("/api/v1/identity/registrations", new { displayName = "" }, TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(first, 400, "validation_failed");
        using var second = await client.PostAsJsonAsync("/api/v1/identity/registrations", new { displayName = "" }, TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(second, 429, "rate_limit_exceeded");
        Assert.NotNull(second.Headers.RetryAfter);
        using var health = await client.GetAsync("/health/live", TestContext.Current.CancellationToken); Assert.Equal(200, (int)health.StatusCode);
    }
}
