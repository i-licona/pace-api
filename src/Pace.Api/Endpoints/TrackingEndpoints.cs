using Microsoft.AspNetCore.Mvc;
using Pace.Api.Contracts.Tracking;
using Pace.Api.Tracking;
using Pace.Application.Tracking.UploadTrackBatch;
using Pace.Application.Tracking.GetTrackSynchronizationStatus;
using Pace.Application.Tracking.CompleteTrackUpload;
using Pace.Application.Tracking.GetActivityTrack;
namespace Pace.Api.Endpoints;

public static class TrackingEndpoints
{
    public static IEndpointRouteBuilder MapTrackingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var batch = endpoints.MapPost("/api/v1/activities/{activityId}/track-points/batches",
            async (Guid activityId, UploadTrackBatchRequest request, UploadTrackBatchHandler handler, CancellationToken ct) =>
                (await handler.HandleAsync(request.ToCommand(activityId), ct)).ToTrackHttp())
            .WithName("UploadTrackBatch").RequireAuthorization("tracking.self").RequireRateLimiting("tracking.mutation")
            .Accepts<UploadTrackBatchRequest>("application/json").Produces<TrackBatchResponse>(200);
        foreach (var status in new[] { 400, 401, 403, 404, 409, 413, 415, 422, 429, 500, 503 })
            batch.Produces<ProblemDetails>(status, "application/problem+json");
        var complete = endpoints.MapPost("/api/v1/activities/{activityId}/track/complete",
            async (Guid activityId, CompleteTrackUploadRequest request, CompleteTrackUploadHandler handler, CancellationToken ct) =>
                (await handler.HandleAsync(request.ToCommand(activityId), ct)).ToTrackHttp())
            .WithName("CompleteTrackUpload").RequireAuthorization("tracking.self").RequireRateLimiting("tracking.mutation")
            .Accepts<CompleteTrackUploadRequest>("application/json").Produces<CompleteTrackUploadResponse>(200);
        foreach (var status in new[] { 400, 401, 403, 404, 409, 413, 415, 422, 429, 500, 503 })
            complete.Produces<ProblemDetails>(status, "application/problem+json");
        var statusRoute = endpoints.MapGet("/api/v1/activities/{activityId}/track/sync-status",
            async (Guid activityId, HttpContext context, GetTrackSynchronizationStatusHandler handler, CancellationToken ct) =>
            {
                if (context.Request.Query.Count != 0) throw new BadHttpRequestException("Unknown tracking query.", 400);
                return (await handler.HandleAsync(new(activityId), ct)).ToTrackReadHttp(TrackSynchronizationStatusResponse.From);
            }).WithName("GetTrackSynchronizationStatus").RequireAuthorization("tracking.self").RequireRateLimiting("tracking.read")
            .Produces<TrackSynchronizationStatusResponse>(200);
        foreach (var status in new[] { 400, 401, 403, 404, 409, 429, 500, 503 })
            statusRoute.Produces<ProblemDetails>(status, "application/problem+json");
        var pointsRoute = endpoints.MapGet("/api/v1/activities/{activityId}/track-points",
            async (Guid activityId, TrackPageRequest request, GetActivityTrackHandler handler, CancellationToken ct) =>
                (await handler.HandleAsync(request.Query with { ActivityId = activityId }, ct)).ToTrackReadHttp(TrackPageResponse.From))
            .WithName("GetActivityTrack").RequireAuthorization("tracking.self").RequireRateLimiting("tracking.read").Produces<TrackPageResponse>(200);
        foreach (var status in new[] { 400, 401, 403, 404, 409, 422, 429, 500, 503 }) pointsRoute.Produces<ProblemDetails>(status, "application/problem+json");
        return endpoints;
    }
}
