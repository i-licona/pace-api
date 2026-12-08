using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Api;

public sealed class ErrorOwnershipTests
{
    [Theory]
    [InlineData("/__test/throw?secret=SECRET", 500, "internal_error")]
    [InlineData("/__test/bad/400", 400, "invalid_request")]
    [InlineData("/__test/bad/413", 413, "payload_too_large")]
    [InlineData("/__test/bad/415", 415, "unsupported_media_type")]
    [InlineData("/__test/status/401", 401, "authentication_required")]
    [InlineData("/__test/status/429", 429, "rate_limit_exceeded")]
    [InlineData("/__test/status/418", 418, "http_error")]
    [InlineData("/__test/status/503", 503, "service_unavailable")]
    [InlineData("/__test/twice", 400, "invalid_request")]
    [InlineData("/__test/result/NotFound/resource_not_found", 404, "resource_not_found")]
    [InlineData("/__test/result/Conflict/conflict", 409, "conflict")]
    [InlineData("/__test/result/Conflict/concurrency_conflict", 409, "concurrency_conflict")]
    [InlineData("/__test/result/RuleViolation/business_rule_violated", 422, "business_rule_violated")]
    [InlineData("/__test/result/Unexpected/unknown", 500, "internal_error")]
    [InlineData("/__test/result/Unavailable/service_unavailable", 503, "service_unavailable")]
    [InlineData("/__test/result/Forbidden/access_denied", 403, "access_denied")]
    [InlineData("/__test/result/Forbidden/identity_disabled", 403, "identity_disabled")]
    [InlineData("/__test/status/406", 406, "http_error")]
    [InlineData("/__test/challenge", 401, "authentication_required")]
    [InlineData("/__test/forbid", 403, "access_denied")]
    public async Task All_paths_share_one_contract(string path, int status, string code)
    {
        using var factory = new PaceApiFactory(environment: "Production"); using var client = factory.CreateClient();
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(response, status, code);
        Assert.DoesNotContain(factory.Logs.Messages, message => message.Contains("SECRET", StringComparison.Ordinal));
        if (path.StartsWith("/__test/throw", StringComparison.Ordinal))
            Assert.Single(factory.Logs.Messages, message => message.Contains("Unhandled System.InvalidOperationException", StringComparison.Ordinal));
        if (status == 401) Assert.Contains("Bearer", response.Headers.WwwAuthenticate.ToString());
    }
    [Fact]
    public async Task Preserves_existing_bodies_and_method_headers()
    {
        using var factory = new PaceApiFactory(); using var client = factory.CreateClient();
        using var existing = await client.GetAsync("/__test/body", TestContext.Current.CancellationToken);
        Assert.Equal("existing", await existing.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var method = await client.PostAsync("/api/v1/system/info", null, TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(method, 405, "method_not_allowed");
        Assert.Contains("GET", method.Content.Headers.Allow);
        using var head = await client.SendAsync(new(HttpMethod.Head, "/__test/head"), TestContext.Current.CancellationToken);
        Assert.Equal(404, (int)head.StatusCode); Assert.Empty(await head.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }
}
