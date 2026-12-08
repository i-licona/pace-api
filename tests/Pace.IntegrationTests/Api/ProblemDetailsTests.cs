using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Pace.IntegrationTests.Infrastructure;
using Xunit;

namespace Pace.IntegrationTests.Api;

public sealed class ProblemDetailsTests
{
    [Fact]
    public async Task Unknown_route_returns_rfc9457_problem_details()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/not-a-route", cancellationToken);
        var contentType = response.Content.Headers.ContentType;

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", contentType?.MediaType);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(StatusCodes.Status404NotFound, body.RootElement.GetProperty("status").GetInt32());
        Assert.True(body.RootElement.TryGetProperty("traceId", out var traceId));
        Assert.False(string.IsNullOrWhiteSpace(traceId.GetString()));
    }

    [Fact]
    public async Task Exception_handler_hides_sensitive_exception_details()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory();
        var handler = Assert.Single(factory.Services.GetServices<IExceptionHandler>());
        var responseBody = new MemoryStream();
        var context = new DefaultHttpContext
        {
            RequestServices = factory.Services,
            Response = { Body = responseBody },
        };
        context.TraceIdentifier = "test-trace-id";
        var exception = new InvalidOperationException("sensitive exception detail");

        var handled = await handler.TryHandleAsync(context, exception, cancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);

        responseBody.Position = 0;
        using var body = await JsonDocument.ParseAsync(responseBody, cancellationToken: cancellationToken);
        var json = body.RootElement.GetRawText();
        Assert.Equal(StatusCodes.Status500InternalServerError, body.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("test-trace-id", body.RootElement.GetProperty("traceId").GetString());
        Assert.DoesNotContain("sensitive exception detail", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("stackTrace", json, StringComparison.OrdinalIgnoreCase);
    }
}
