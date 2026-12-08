using Pace.Application.Health;
using Pace.Api.ErrorHandling;
using Microsoft.AspNetCore.Mvc;

namespace Pace.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health/live", () => TypedResults.Ok(new HealthStatusResponse("Healthy")))
            .AllowAnonymous().WithName("GetLiveness");

        endpoints.MapGet("/health/ready", async Task<IResult> (
            IDatabaseReadinessProbe databaseReadinessProbe,
            CancellationToken cancellationToken) =>
        {
            var healthy = await databaseReadinessProbe.CanConnectAsync(cancellationToken);
            var response = new HealthStatusResponse("Healthy");

            return healthy
                ? Results.Ok(response)
                : new UnhealthyResult();
        })
        .AllowAnonymous().WithName("GetReadiness")
        .Produces<HealthStatusResponse>(StatusCodes.Status200OK, "application/json")
        .Produces<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json");

        return endpoints;
    }

}

public sealed record HealthStatusResponse(string Status);
file sealed class UnhealthyResult : IResult
{
    public Task ExecuteAsync(HttpContext context) => context.RequestServices.GetRequiredService<ApiProblemResponder>()
        .WriteAsync(context, ErrorCatalog.Status(503));
}
