namespace Pace.Api.Endpoints;

public static class SystemEndpoints
{
    public static IEndpointRouteBuilder MapSystemEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/system/info", () => TypedResults.Ok(new SystemInfoResponse(
                Application: "PACE",
                Version: "1.0.0",
                Status: "Running")))
            .AllowAnonymous().WithName("GetSystemInfo");

        return endpoints;
    }

}

public sealed record SystemInfoResponse(string Application, string Version, string Status);