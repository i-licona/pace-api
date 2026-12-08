using Microsoft.AspNetCore.Mvc;
using Pace.Api.Athletes;
using Pace.Api.Contracts.Athletes;
using Pace.Application.Athletes.CreateAthlete;
using Pace.Application.Athletes.GetCurrentAthlete;
using Pace.Application.Athletes.UpdateAthlete;
namespace Pace.Api.Endpoints;

public static class AthleteEndpoints
{
    public static IEndpointRouteBuilder MapAthleteEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var create = endpoints.MapPost("/api/v1/athletes", async (CreateAthleteRequest request, CreateAthleteHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(request.ToCommand(), ct)).ToAthleteHttp(created: true))
            .WithName("CreateAthlete").RequireAuthorization("athletes.self").RequireRateLimiting("athletes.create");
        create.Accepts<CreateAthleteRequest>("application/json");
        Configure(create, 201, [400,401,403,409,413,415,422,429,500,503]);
        var read = endpoints.MapGet("/api/v1/athletes/me", async (GetCurrentAthleteHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetCurrentAthleteQuery(), ct)).ToAthleteHttp())
            .WithName("GetCurrentAthlete").RequireAuthorization("athletes.self").RequireRateLimiting("athletes.read");
        Configure(read, 200, [401,403,404,409,429,500,503]);
        var update = endpoints.MapPatch("/api/v1/athletes/me", async (UpdateAthleteRequest request, HttpContext context, UpdateAthleteHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(request.ToCommand(AthleteRevisionCodec.Decode(context.Request.Headers)), ct)).ToAthleteHttp())
            .WithName("UpdateAthlete").RequireAuthorization("athletes.self").RequireRateLimiting("athletes.update");
        update.Accepts<UpdateAthleteRequest>("application/json");
        Configure(update, 200, [400,401,403,404,409,412,413,415,422,428,429,500,503]);
        return endpoints;
    }
    private static void Configure(RouteHandlerBuilder endpoint, int success, int[] errors)
    {
        endpoint.Produces<AthleteResponse>(success);
        foreach (var status in errors) endpoint.Produces<ProblemDetails>(status,"application/problem+json");
    }
}
