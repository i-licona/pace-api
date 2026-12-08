using Microsoft.AspNetCore.Mvc;
using Pace.Api.Activities;
using Pace.Api.Contracts.Activities;
using Pace.Application.Activities.StartActivity;
using Pace.Application.Activities.PauseActivity;
using Pace.Application.Activities.ResumeActivity;
using Pace.Application.Activities.FinishActivity;
using Pace.Application.Activities.DiscardActivity;
using Pace.Application.Activities.GetActivity;
using Pace.Application.Activities.GetActivityHistory;
namespace Pace.Api.Endpoints;

public static class ActivityEndpoints
{
    public static IEndpointRouteBuilder MapActivityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var start=endpoints.MapPost("/api/v1/activities",async(StartActivityRequest request,StartActivityHandler handler,CancellationToken ct)=>(await handler.HandleAsync(request.ToCommand(),ct)).ToActivityHttp()).WithName("StartActivity");
        ConfigureMutation(start,201,true);start.Accepts<StartActivityRequest>("application/json");
        ConfigureMutation(endpoints.MapPost("/api/v1/activities/{id}/pause",async(Guid id,LifecycleOperationRequest request,PauseActivityHandler handler,CancellationToken ct)=>
            (await handler.HandleAsync(new(id,request.OperationId,request.SequenceNumber,request.Occurrence()),ct)).ToActivityHttp()).WithName("PauseActivity"),200);
        ConfigureMutation(endpoints.MapPost("/api/v1/activities/{id}/resume",async(Guid id,LifecycleOperationRequest request,ResumeActivityHandler handler,CancellationToken ct)=>
            (await handler.HandleAsync(new(id,request.OperationId,request.SequenceNumber,request.Occurrence()),ct)).ToActivityHttp()).WithName("ResumeActivity"),200);
        ConfigureMutation(endpoints.MapPost("/api/v1/activities/{id}/finish",async(Guid id,LifecycleOperationRequest request,FinishActivityHandler handler,CancellationToken ct)=>
            (await handler.HandleAsync(new(id,request.OperationId,request.SequenceNumber,request.Occurrence()),ct)).ToActivityHttp()).WithName("FinishActivity"),202);
        ConfigureMutation(endpoints.MapPost("/api/v1/activities/{id}/discard",async(Guid id,LifecycleOperationRequest request,DiscardActivityHandler handler,CancellationToken ct)=>
            (await handler.HandleAsync(new(id,request.OperationId,request.SequenceNumber,request.Occurrence()),ct)).ToActivityHttp()).WithName("DiscardActivity"),200);
        var detail=endpoints.MapGet("/api/v1/activities/{id}",async(Guid id,GetActivityHandler handler,CancellationToken ct)=>(await handler.HandleAsync(new(id),ct)).ToActivityHttp()).WithName("GetActivity");
        var history=endpoints.MapGet("/api/v1/activities",async(ActivityHistoryRequest request,GetActivityHistoryHandler handler,CancellationToken ct)=>(await handler.HandleAsync(request.Query,ct)).ToActivityHttp()).WithName("GetActivityHistory");
        detail.Produces<ActivityResponse>(200);history.Produces<ActivityHistoryResponse>(200);
        foreach(var read in new[]{detail,history})
        {
            read.RequireAuthorization("activities.self").RequireRateLimiting("activities.read");
            foreach(var error in new[]{400,401,403,404,409,429,500,503})read.Produces<ProblemDetails>(error,"application/problem+json");
        }
        history.Produces<ProblemDetails>(422,"application/problem+json");
        return endpoints;
    }
    private static void ConfigureMutation(RouteHandlerBuilder route,int status,bool start=false)
    {
        route.RequireAuthorization("activities.self").RequireRateLimiting("activities.mutation");route.Produces<ActivityResponse>(status);
        if(start)route.Produces<ActivityResponse>(200);else route.Accepts<LifecycleOperationRequest>("application/json");
        foreach(var error in new[]{400,401,403,404,409,413,415,422,429,500,503})route.Produces<ProblemDetails>(error,"application/problem+json");
    }
}
