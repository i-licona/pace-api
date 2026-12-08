using Pace.Application.Athletes;
using Pace.Application.Common;
namespace Pace.Application.Tracking.GetTrackSynchronizationStatus;

public sealed class GetTrackSynchronizationStatusHandler(ICurrentAthleteResolver resolver,
    ITrackReadExecutor executor, TrackingPolicy policy)
{
    public async Task<Result<TrackSynchronizationStatus>> HandleAsync(GetTrackSynchronizationStatusQuery query, CancellationToken ct)
    {
        var actor = await resolver.ResolveAsync(ct);
        if (!actor.IsSuccess) return Result<TrackSynchronizationStatus>.Failure(actor.Error!);
        return await executor.ExecuteAsync(actor.Value.AthleteId, query.ActivityId, async (activity, repository, token) =>
        {
            var upload = await repository.ReadUploadAsync(token);
            var ranges = upload is null ? [] : await repository.ReadMissingRangesAsync(policy.MaxMissingRanges + 1, token);
            return Result<TrackSynchronizationStatus>.Success(new(query.ActivityId, upload?.Status ?? "Receiving",
                upload?.ReceivedPointCount ?? 0, upload?.HighestReceivedSequence ?? 0,
                ranges.Take(policy.MaxMissingRanges).ToArray(), ranges.Count > policy.MaxMissingRanges,
                upload?.LastReceivedAtUtc, upload?.CompletedAtUtc, TrackClassificationReference.From(activity, upload)));
        }, ct);
    }
}
