using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Api;

public sealed class StartedResponseTests
{
    [Fact]
    public async Task Started_response_is_terminated_without_appending_problem_json()
    {
        await using var host = await KestrelErrorFixture.StartAsync(TestContext.Current.CancellationToken);
        using var response = await host.Client.GetAsync("/started", HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
        Assert.Equal(200, (int)response.StatusCode);
        var exception = await Record.ExceptionAsync(() => response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.NotNull(exception); Assert.NotEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
