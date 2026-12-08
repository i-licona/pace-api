using Microsoft.AspNetCore.Mvc;
using Pace.Api.Contracts.Identity;
using Pace.Api.ErrorHandling;
using Pace.Application.Identity;
using Pace.Application.Identity.RegisterIdentity;
using Pace.Application.Identity.GetCurrentIdentity;
namespace Pace.Api.Endpoints;

public static class IdentityEndpoints
{
    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var register = endpoints.MapPost("/api/v1/identity/registrations", async (RegisterIdentityRequest request, RegisterIdentityHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new(request.DisplayName), ct)).ToHttp(IdentityResponse.From))
            .WithName("RegisterIdentity").RequireAuthorization("identity.register").RequireRateLimiting("identity.register");
        var me = endpoints.MapGet("/api/v1/identity/me", async (GetCurrentIdentityHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCurrentIdentityQuery(), ct)).ToHttp(IdentityResponse.From)).WithName("GetCurrentIdentity")
            .RequireAuthorization("identity.read").RequireRateLimiting("identity.read");
        foreach (var endpoint in new[] { register, me })
        {
            endpoint.Produces<IdentityResponse>(200);
            foreach (var status in new[] { 400, 401, 403, 409, 413, 415, 429, 500, 503 }) endpoint.Produces<ProblemDetails>(status, "application/problem+json");
        }
        return endpoints;
    }
}
