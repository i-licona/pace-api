using System.Text.Json;
using Xunit;
namespace Pace.IntegrationTests.Infrastructure;

public static class ProblemContractAssertions
{
    public static async Task<JsonElement> AssertProblem(HttpResponseMessage response, int status, string code)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var json = JsonDocument.Parse(content);
        var body = json.RootElement;
        Assert.Equal(status, body.GetProperty("status").GetInt32()); Assert.Equal(code, body.GetProperty("errorCode").GetString());
        Assert.Equal($"urn:pace:problem:{code}", body.GetProperty("type").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("?", body.GetProperty("instance").GetString()!);
        Assert.DoesNotContain("SECRET", content); Assert.True(response.Headers.CacheControl?.NoStore);
        return body.Clone();
    }
}
