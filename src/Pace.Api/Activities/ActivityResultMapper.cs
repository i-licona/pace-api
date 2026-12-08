using Pace.Api.Contracts.Activities;
using Pace.Api.ErrorHandling;
using Pace.Application.Activities;
using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Api.Activities;

public static class ActivityResultMapper
{
    public static IResult ToActivityHttp(this Result<AcceptedActivityOutcome> result)=>result.IsSuccess?new MutationResult(result.Value):result.ToHttp();
    public static IResult ToActivityHttp(this Result<ActivitySnapshot> result)=>result.IsSuccess?new SnapshotResult(result.Value):result.ToHttp();
    public static IResult ToActivityHttp(this Result<ActivityHistoryPage> result)=>result.IsSuccess?new HistoryResult(result.Value):result.ToHttp();
    private sealed class HistoryResult(ActivityHistoryPage page):IResult
    {
        public async Task ExecuteAsync(HttpContext context)
        {context.Response.Headers.CacheControl="no-store";await Results.Ok(ActivityHistoryResponse.From(page)).ExecuteAsync(context);}
    }
    private sealed class MutationResult(AcceptedActivityOutcome outcome):IResult
    {
        public async Task ExecuteAsync(HttpContext context)
        {
            context.Response.Headers.CacheControl="no-store";
            context.Response.Headers["Idempotency-Replayed"]=outcome.IsReplay?"true":"false";
            if(outcome.Action is ActivityOperationType.Start or ActivityOperationType.Finish)context.Response.Headers.Location=$"/api/v1/activities/{outcome.Snapshot.Id}";
            var status=outcome.Action==ActivityOperationType.Finish?202:outcome.Action==ActivityOperationType.Start&&!outcome.IsReplay?201:200;
            await Results.Json(ActivityResponse.From(outcome.Snapshot),statusCode:status).ExecuteAsync(context);
        }
    }
    private sealed class SnapshotResult(ActivitySnapshot value):IResult
    {
        public async Task ExecuteAsync(HttpContext context)
        {context.Response.Headers.CacheControl="no-store";await Results.Ok(ActivityResponse.From(value)).ExecuteAsync(context);}
    }
}
