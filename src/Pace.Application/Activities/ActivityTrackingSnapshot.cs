namespace Pace.Application.Activities;

public sealed record ActivityTrackingSnapshot(Guid ActivityId, Guid AthleteId,
    bool CanReceiveNewPoints, bool CanCompleteUpload, DateTimeOffset StartedAtUtc,
    DateTimeOffset? FinishedAtUtc, Guid ActivityRevision);
