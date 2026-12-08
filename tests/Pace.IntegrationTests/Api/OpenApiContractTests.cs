using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Api;

public sealed class OpenApiContractTests
{
    [Fact]
    public async Task Documents_bearer_error_extensions_and_anonymous_readiness()
    {
        using var factory = new PaceApiFactory(); using var client = factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var root = json.RootElement; var paths = root.GetProperty("paths");
        Assert.DoesNotContain(paths.EnumerateObject(), x => x.Name.StartsWith("/__test", StringComparison.Ordinal));
        var me = paths.GetProperty("/api/v1/identity/me").GetProperty("get"); Assert.True(me.TryGetProperty("security", out _));
        Assert.True(root.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Bearer", out _));
        Assert.Contains(root.GetProperty("components").GetProperty("schemas").EnumerateObject(), x => x.Value.TryGetProperty("properties", out var properties) && properties.TryGetProperty("errorCode", out _));
        Assert.True(me.GetProperty("responses").GetProperty("401").GetProperty("headers").TryGetProperty("WWW-Authenticate", out _));
        Assert.True(paths.GetProperty("/health/ready").GetProperty("get").GetProperty("responses").GetProperty("503").GetProperty("content").TryGetProperty("application/problem+json", out _));
    }
}
