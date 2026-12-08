namespace Pace.Application.Tracking.GetActivityTrack;
public sealed record GetActivityTrackQuery(Guid ActivityId, int? Limit = null, string? Cursor = null, IReadOnlyList<string>? InvalidFields = null);
public sealed record ClassifiedTrackPoint(TrackPointSnapshot Observation, string TimeClassification);
public sealed record ActivityTrackPage(Guid ActivityId, IReadOnlyList<ClassifiedTrackPoint> Items,
    string? NextCursor, bool HasMore, TrackClassificationReference ClassificationReference);
