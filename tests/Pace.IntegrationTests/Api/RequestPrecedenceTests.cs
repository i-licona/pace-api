using System.Text;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Api;

public sealed class RequestPrecedenceTests
{
    [Theory]
    [InlineData(false, 401, "authentication_required")]
    [InlineData(true, 403, "access_denied")]
    public async Task Authorization_precedes_binding(bool token, int status, string code)
    {
        using var factory = new PaceApiFactory(); using var client = factory.CreateClient();
        if (token) client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Oidc.Token(scope: null));
        using var response = await client.PostAsync("/api/v1/identity/registrations", new StringContent("{", Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(response, status, code);
    }
}
