using System.Net.Http.Json;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

public sealed class AthleteOpenApiContractTests
{
    [Fact]
    public async Task Public_document_describes_three_private_operations_and_precise_field_contracts()
    {
        using var factory=new PaceApiFactory();using var client=factory.CreateClient();
        var document=await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json",TestContext.Current.CancellationToken);
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null&&!File.Exists(Path.Combine(root.FullName,"Pace.sln")))root=root.Parent;
        Assert.NotNull(root);
        var contract=File.ReadAllText(Path.Combine(root.FullName,"specs/003-athlete-profile/contracts/openapi.yaml"));
        var behavior=File.ReadAllText(Path.Combine(root.FullName,"specs/003-athlete-profile/contracts/behavior.md"));
        var paths=document.GetProperty("paths");Assert.Equal(2,paths.EnumerateObject().Count(p=>p.Name.StartsWith("/api/v1/athletes",StringComparison.Ordinal)));
        Assert.DoesNotContain(paths.EnumerateObject(),p=>p.Name.StartsWith("/__test",StringComparison.Ordinal));
        foreach(var (path,method,success) in new[]{("/api/v1/athletes","post","201"),("/api/v1/athletes/me","get","200"),("/api/v1/athletes/me","patch","200")})
        {
            Assert.Contains(path,contract);
            var op=paths.GetProperty(path).GetProperty(method);
            Assert.Contains("operationId: "+op.GetProperty("operationId").GetString(),contract);Assert.NotEmpty(op.GetProperty("security").EnumerateArray());
            var responses=op.GetProperty("responses");Assert.False(responses.TryGetProperty("304",out _));
            foreach(var status in new[]{"401","403","409","429","500","503"})Assert.True(responses.TryGetProperty(status,out _));
            var headers=responses.GetProperty(success).GetProperty("headers");Assert.True(headers.TryGetProperty("ETag",out _));Assert.True(headers.TryGetProperty("Cache-Control",out _));
            if(method=="post")Assert.True(headers.TryGetProperty("Location",out _));
            if(method!="get")Assert.True(op.GetProperty("requestBody").GetProperty("content").TryGetProperty("application/json",out _));
        }
        var patch=paths.GetProperty("/api/v1/athletes/me").GetProperty("patch");
        Assert.Contains(patch.GetProperty("parameters").EnumerateArray(),p=>p.GetProperty("name").GetString()=="If-Match"&&p.GetProperty("required").GetBoolean());
        var schemas=document.GetProperty("components").GetProperty("schemas");
        foreach(var name in new[]{"CreateAthleteRequest","UpdateAthleteRequest"})
        {
            var schema=schemas.GetProperty(name);Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
            var props=schema.GetProperty("properties");Assert.True(props.TryGetProperty("preferredDistanceUnit",out _));
            Assert.False(props.GetProperty("displayName").TryGetProperty("maxLength",out _));
            Assert.DoesNotContain("OptionalField",schema.GetRawText());Assert.False(props.TryGetProperty("identityId",out _));
        }
        foreach(var code in new[]{"athlete_not_found","athlete_already_exists","username_already_taken","validation_error","precondition_required","athlete_concurrency_conflict"})Assert.Contains(code,behavior);
        var responseBlock=contract.Split("    AthleteResponse:",StringSplitOptions.None)[1].Split("    CreateAthleteRequest:",StringSplitOptions.None)[0];
        var expectedFields=System.Text.RegularExpressions.Regex.Matches(responseBlock,@"^        ([a-zA-Z][a-zA-Z0-9]*):$",System.Text.RegularExpressions.RegexOptions.Multiline).Select(m=>m.Groups[1].Value).Order().ToArray();
        var profile=schemas.GetProperty("AthleteResponse").GetProperty("properties");
        Assert.Equal(expectedFields,profile.EnumerateObject().Select(p=>p.Name).Order().ToArray());Assert.Equal(8,profile.EnumerateObject().Count());Assert.False(profile.TryGetProperty("version",out _));
    }
}
