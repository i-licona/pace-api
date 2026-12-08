using Pace.Application.Tracking;
using Pace.Application.Tracking.GetTrackSynchronizationStatus;
namespace Pace.Api.Contracts.Tracking;

public sealed record TrackMissingRangeResponse(long From, long To);
public sealed record TrackClassificationReferenceResponse(DateTimeOffset StartedAtUtc, DateTimeOffset? FinishedAtUtc,
    int ToleranceSeconds, bool IsFinal)
{
    public static TrackClassificationReferenceResponse From(TrackClassificationReference reference) =>
        new(reference.StartedAtUtc, reference.FinishedAtUtc, reference.ToleranceSeconds, reference.IsFinal);
}
public sealed record TrackSynchronizationStatusResponse(Guid ActivityId, string UploadStatus, long ReceivedPointCount,
    long HighestReceivedSequence, IReadOnlyList<TrackMissingRangeResponse> MissingSequenceRanges,
    bool MissingRangesTruncated, DateTimeOffset? LastReceivedAtUtc, DateTimeOffset? CompletedAtUtc,
    TrackClassificationReferenceResponse ClassificationReference)
{
    public static TrackSynchronizationStatusResponse From(TrackSynchronizationStatus status) => new(status.ActivityId,
        status.UploadStatus, status.ReceivedPointCount, status.HighestReceivedSequence,
        status.MissingSequenceRanges.Select(r => new TrackMissingRangeResponse(r.From, r.To)).ToArray(),
        status.MissingRangesTruncated, status.LastReceivedAtUtc, status.CompletedAtUtc,
        TrackClassificationReferenceResponse.From(status.ClassificationReference));
}
