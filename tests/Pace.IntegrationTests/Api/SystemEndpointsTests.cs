using System.Net;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
using Xunit;

namespace Pace.IntegrationTests.Api;

[Collection(PostgresCollection.Name)]
public sealed class SystemEndpointsTests(PostgresFixture postgresFixture)
{
    [Fact]
    public async Task Liveness_is_healthy_without_a_database_connection()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("Healthy", body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Readiness_is_unhealthy_without_a_database_connection()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready", cancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("service_unavailable", body.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Readiness_is_unhealthy_with_malformed_connection_configuration()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory("not-a-valid-connection-string");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready", cancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("service_unavailable", body.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Readiness_is_healthy_with_postgres()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgresFixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("Healthy", body.RootElement.GetProperty("status").GetString());
        Assert.DoesNotContain("pace_test", await response.Content.ReadAsStringAsync(cancellationToken), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task System_info_matches_the_public_contract()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgresFixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/system/info", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("PACE", body.RootElement.GetProperty("application").GetString());
        Assert.Equal("1.0.0", body.RootElement.GetProperty("version").GetString());
        Assert.Equal("Running", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(3, body.RootElement.EnumerateObject().Count());
    }

    [Fact]
    public async Task Openapi_document_is_available_only_in_development()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var developmentFactory = new PaceApiFactory(postgresFixture.ConnectionString);
        using var developmentClient = developmentFactory.CreateClient();
        using var developmentResponse = await developmentClient.GetAsync("/openapi/v1.json", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, developmentResponse.StatusCode);
        using var document = JsonDocument.Parse(await developmentResponse.Content.ReadAsStringAsync(cancellationToken));
        var paths = document.RootElement.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/health/live", out _));
        var readinessResponses = paths.GetProperty("/health/ready").GetProperty("get").GetProperty("responses");
        Assert.True(readinessResponses.TryGetProperty("503", out var serviceUnavailable));
        Assert.True(serviceUnavailable.GetProperty("content").TryGetProperty("application/problem+json", out _));
        var systemResponse = paths.GetProperty("/api/v1/system/info").GetProperty("get")
            .GetProperty("responses").GetProperty("200");
        Assert.True(systemResponse.GetProperty("content").TryGetProperty("application/json", out _));

        using var productionFactory = new PaceApiFactory(postgresFixture.ConnectionString, "Production");
        using var productionClient = productionFactory.CreateClient();
        using var productionResponse = await productionClient.GetAsync("/openapi/v1.json", cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, productionResponse.StatusCode);
    }
}