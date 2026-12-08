using System.Net.Http.Json;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Tracking;

public sealed class TrackingOpenApiTests
{
    [Fact]
    public async Task Four_registered_operations_match_promised_statuses_headers_and_schema_shapes()
    {
        var ct = TestContext.Current.CancellationToken; using var factory = new PaceApiFactory(); using var client = factory.CreateClient();
        var actual = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", ct);
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "Pace.sln"))) root = root.Parent;
        Assert.NotNull(root); using var expectedDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(root.FullName, "specs/005-gps-tracking/contracts/openapi.yaml")));
        var expected = expectedDocument.RootElement;
        foreach (var path in expected.GetProperty("paths").EnumerateObject())
        foreach (var method in path.Value.EnumerateObject())
        {
            var operation = actual.GetProperty("paths").GetProperty(path.Name).GetProperty(method.Name);
            Assert.Equal(method.Value.GetProperty("operationId").GetString(), operation.GetProperty("operationId").GetString());
            Assert.NotEmpty(operation.GetProperty("security").EnumerateArray());
            Assert.Equal(method.Value.GetProperty("responses").EnumerateObject().Select(p => p.Name).Order(), operation.GetProperty("responses").EnumerateObject().Select(p => p.Name).Order());
            foreach (var response in operation.GetProperty("responses").EnumerateObject())
            {
                Assert.True(response.Value.GetProperty("headers").TryGetProperty("Cache-Control", out _));
                if (method.Name == "post" && response.Name == "200") Assert.True(response.Value.GetProperty("headers").TryGetProperty("Idempotency-Replayed", out _));
                Assert.False(response.Value.GetProperty("headers").TryGetProperty("ETag", out _));
            }
        }
        var schemas = actual.GetProperty("components").GetProperty("schemas");
        foreach (var schema in expected.GetProperty("components").GetProperty("schemas").EnumerateObject())
        {
            var defined = schemas.GetProperty(schema.Name);
            if (schema.Value.TryGetProperty("required", out var required))
                Assert.Equal(required.EnumerateArray().Select(v => v.GetString()).Order(), defined.GetProperty("required").EnumerateArray().Select(v => v.GetString()).Order());
            if (schema.Value.TryGetProperty("properties", out var properties))
                Assert.Equal(properties.EnumerateObject().Select(p => p.Name).Order(), defined.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order());
        }
        Assert.DoesNotContain(actual.GetProperty("paths").EnumerateObject(), p => p.Name.StartsWith("/__test", StringComparison.Ordinal));
    }
}
