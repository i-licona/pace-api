using System.Net.Http.Json;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

public sealed class ActivityOpenApiContractTests
{
    [Fact]
    public async Task Generated_contract_has_seven_private_operations_precise_schema_and_replay_headers()
    {
        using var factory=new PaceApiFactory();using var client=factory.CreateClient();var doc=await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json",TestContext.Current.CancellationToken);
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null&&!File.Exists(Path.Combine(root.FullName,"Pace.sln")))root=root.Parent;
        Assert.NotNull(root);
        // The checked-in contract uses JSON syntax, valid YAML1.2, so no reader package is needed.
        using var expectedDocument=JsonDocument.Parse(File.ReadAllText(Path.Combine(root.FullName,"specs/004-running-activities/contracts/openapi.yaml")));
        var expected=expectedDocument.RootElement;
        var paths=doc.GetProperty("paths");
        var lifecyclePaths=expected.GetProperty("paths").EnumerateObject().Select(p=>p.Name).ToHashSet(StringComparer.Ordinal);
        using var trackingContract=JsonDocument.Parse(File.ReadAllText(Path.Combine(root.FullName,"specs/005-gps-tracking/contracts/openapi.yaml")));
        var permittedPaths=lifecyclePaths.Concat(trackingContract.RootElement.GetProperty("paths").EnumerateObject().Select(p=>p.Name)).ToHashSet(StringComparer.Ordinal);
        // Tracking adds nested paths; all seven original lifecycle operations still require exact contract comparison.
        foreach(var path in paths.EnumerateObject().Where(p=>p.Name.StartsWith("/api/v1/activities",StringComparison.Ordinal))) Assert.Contains(path.Name,permittedPaths);
        var operations=paths.EnumerateObject().Where(p=>lifecyclePaths.Contains(p.Name)).SelectMany(p=>p.Value.EnumerateObject().Select(o=>(Path:p.Name,Method:o.Name,Value:o.Value))).ToArray();Assert.Equal(7,operations.Length);
        foreach(var operation in operations)
        {
            var promised=expected.GetProperty("paths").GetProperty(operation.Path).GetProperty(operation.Method);
            Assert.Equal(promised.GetProperty("operationId").GetString(),operation.Value.GetProperty("operationId").GetString());
            Assert.NotEmpty(operation.Value.GetProperty("security").EnumerateArray());var responses=operation.Value.GetProperty("responses");
            Assert.Equal(promised.GetProperty("responses").EnumerateObject().Select(p=>p.Name).Order(),responses.EnumerateObject().Select(p=>p.Name).Order());
            Assert.False(responses.TryGetProperty("304",out _));Assert.True(responses.TryGetProperty("default",out _));
            foreach(var status in new[]{"401","403","404","409","429","500","503"})Assert.True(responses.TryGetProperty(status,out _));
            foreach(var response in responses.EnumerateObject())
            {
                Assert.True(response.Value.GetProperty("headers").TryGetProperty("Cache-Control",out _));
                Assert.False(response.Value.GetProperty("headers").TryGetProperty("ETag",out _));
                if(operation.Method=="post"&&response.Name is "200" or "201" or "202")Assert.True(response.Value.GetProperty("headers").TryGetProperty("Idempotency-Replayed",out _));
            }
            if(operation.Method=="post")Assert.True(operation.Value.GetProperty("requestBody").GetProperty("content").TryGetProperty("application/json",out _));
        }
        var startDescription=paths.GetProperty("/api/v1/activities").GetProperty("post").GetProperty("description").GetString();
        Assert.Contains("Only InProgress/Paused",startDescription);
        Assert.Contains("Processing",startDescription);
        var finishDescription=paths.GetProperty("/api/v1/activities/{id}/finish").GetProperty("post").GetProperty("description").GetString();
        Assert.Contains("releases",finishDescription);
        Assert.Contains("no job",finishDescription);
        var history=paths.GetProperty("/api/v1/activities").GetProperty("get");Assert.Equal(new[]{"cursor","limit","startedFrom","startedTo","status"},history.GetProperty("parameters").EnumerateArray().Select(p=>p.GetProperty("name").GetString()).Order().ToArray());
        var schemas=doc.GetProperty("components").GetProperty("schemas");var responseSchema=schemas.GetProperty("ActivityResponse");Assert.Equal(12,responseSchema.GetProperty("properties").EnumerateObject().Count());Assert.Equal(12,responseSchema.GetProperty("required").GetArrayLength());
        foreach(var name in new[]{"StartActivityRequest","LifecycleOperationRequest"})
        {
            var schema=schemas.GetProperty(name);Assert.False(schema.GetProperty("additionalProperties").GetBoolean());Assert.True(schema.TryGetProperty("required",out _));
            Assert.False(schema.GetProperty("properties").TryGetProperty("receivedAtUtc",out _));Assert.False(schema.GetProperty("properties").TryGetProperty("athleteId",out _));
        }
        foreach(var name in new[]{"StartActivityRequest","LifecycleOperationRequest","ActivityResponse","ActivityHistoryResponse"})
        {
            var promised=expected.GetProperty("components").GetProperty("schemas").GetProperty(name);var actual=schemas.GetProperty(name);
            Assert.Equal(promised.GetProperty("required").EnumerateArray().Select(p=>p.GetString()).Order(),actual.GetProperty("required").EnumerateArray().Select(p=>p.GetString()).Order());
            Assert.Equal(promised.GetProperty("properties").EnumerateObject().Select(p=>p.Name).Order(),actual.GetProperty("properties").EnumerateObject().Select(p=>p.Name).Order());
        }
        Assert.DoesNotContain(paths.EnumerateObject(),p=>p.Name.StartsWith("/__test",StringComparison.Ordinal));
    }
}
