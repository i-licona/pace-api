using Pace.Api.Contracts.Tracking;
using Pace.Api.ErrorHandling;
using Pace.Application.Common;
using Pace.Application.Tracking;
namespace Pace.Api.Tracking;

public static class TrackResultMapper
{
    public static IResult ToTrackHttp(this Result<TrackWriteOutcome> result) => result.IsSuccess
        ? new AcceptedResult(result.Value) : result.ToHttp();

    public static IResult ToTrackReadHttp<T, TResponse>(this Result<T> result, Func<T, TResponse> map) => result.IsSuccess
        ? new ReadResult<TResponse>(map(result.Value)) : result.ToHttp();

    private sealed class ReadResult<T>(T response) : IResult
    {
        public async Task ExecuteAsync(HttpContext context)
        {
            context.Response.Headers.CacheControl = "no-store";
            await Results.Ok(response).ExecuteAsync(context);
        }
    }

    private sealed class AcceptedResult(TrackWriteOutcome outcome) : IResult
    {
        public async Task ExecuteAsync(HttpContext context)
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["Idempotency-Replayed"] = outcome.Replayed ? "true" : "false";
            if (outcome is TrackBatchOutcome batch)
                await Results.Ok(new TrackBatchResponse(batch.ActivityId, batch.BatchId, batch.AcceptedPointCount,
                    "Accepted", batch.AlreadyProcessed)).ExecuteAsync(context);
            else if (outcome is TrackCompletionOutcome completion)
                await Results.Ok(new CompleteTrackUploadResponse(completion.ActivityId, "Completed", completion.ReceivedPointCount,
                    completion.CompletedAtUtc)).ExecuteAsync(context);
            else throw new InvalidOperationException("Unsupported tracking outcome.");
        }
    }
}
