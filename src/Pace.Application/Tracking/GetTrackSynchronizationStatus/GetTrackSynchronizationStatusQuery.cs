namespace Pace.Application.Tracking.GetTrackSynchronizationStatus;

public sealed record GetTrackSynchronizationStatusQuery(Guid ActivityId);
public sealed record TrackSynchronizationStatus(Guid ActivityId, string UploadStatus, long ReceivedPointCount,
    long HighestReceivedSequence, IReadOnlyList<TrackSequenceRange> MissingSequenceRanges,
    bool MissingRangesTruncated, DateTimeOffset? LastReceivedAtUtc, DateTimeOffset? CompletedAtUtc,
    TrackClassificationReference ClassificationReference);
