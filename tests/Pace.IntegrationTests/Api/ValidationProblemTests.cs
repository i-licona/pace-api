using System.Net.Http.Json;
using System.Text;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Api;

public sealed class ValidationProblemTests
{
    [Theory]
    [InlineData("{", "application/json", 400, "invalid_request")]
    [InlineData("null", "application/json", 400, "invalid_request")]
    [InlineData("{}", "application/json", 400, "validation_failed")]
    [InlineData("{\"displayName\":\"   \"}", "application/json", 400, "validation_failed")]
    [InlineData("{\"displayName\":\"Runner\",\"subject\":\"forged\"}", "application/json", 400, "invalid_request")]
    [InlineData("hello", "text/plain", 415, "unsupported_media_type")]
    public async Task Invalid_requests_are_normalized_before_database_access(string body, string contentType, int status, string code)
    {
        using var factory = new PaceApiFactory(environment: "Production"); using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Oidc.Token());
        using var response = await client.PostAsync("/api/v1/identity/registrations", new StringContent(body, Encoding.UTF8, contentType), TestContext.Current.CancellationToken);
        var json = await ProblemContractAssertions.AssertProblem(response, status, code);
        if (code == "validation_failed") Assert.True(json.GetProperty("errors").TryGetProperty("displayName", out _));
    }
}
