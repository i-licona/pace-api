using System.Net;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Api;

public sealed class ErrorMappingTests
{
    [Theory]
    [InlineData("/missing", 404, "endpoint_not_found")]
    [InlineData("/health/ready", 503, "service_unavailable")]
    public async Task Errors_have_stable_codes_even_with_incompatible_accept(string path, int status, string code)
    {
        using var factory = new PaceApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Accept.ParseAdd("text/html");
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(code, json.RootElement.GetProperty("errorCode").GetString());
        Assert.Equal(status, json.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("traceId").GetString()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("*/*")]
    [InlineData("application/json")]
    [InlineData("application/problem+json")]
    [InlineData("text/html")]
    [InlineData("application/xml")]
    public async Task Error_content_type_is_deterministic(string? accept)
    {
        using var factory = new PaceApiFactory(); using var client = factory.CreateClient();
        if (accept is not null) client.DefaultRequestHeaders.Accept.ParseAdd(accept);
        using var response = await client.GetAsync("/missing", TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(response, 404, "endpoint_not_found");
    }
    [Fact]
    public async Task Identity_database_connection_outage_returns_safe_503()
    {
        using var factory = new PaceApiFactory("Host=127.0.0.1;Port=1;Database=not_real;Username=test;Timeout=1;Command Timeout=1");
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Oidc.Token());
        using var response = await client.GetAsync("/api/v1/identity/me", TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(response, 503, "service_unavailable");
        Assert.DoesNotContain(factory.Logs.Messages, x => x.Contains("SELECT", StringComparison.Ordinal));
    }
}
