using Pace.Application.Tracking.GetActivityTrack;
namespace Pace.Api.Contracts.Tracking;
public sealed record TrackPageResponse(Guid ActivityId, IReadOnlyList<TrackPointResponse> Items, string? NextCursor,
    bool HasMore, TrackClassificationReferenceResponse ClassificationReference)
{
    public static TrackPageResponse From(ActivityTrackPage page) => new(page.ActivityId,
        page.Items.Select(p => new TrackPointResponse(p.Observation.SequenceNumber, p.Observation.Latitude, p.Observation.Longitude,
            p.Observation.RecordedAtUtc, p.Observation.AltitudeMeters, p.Observation.AccuracyMeters, p.Observation.SpeedMetersPerSecond,
            p.Observation.HeadingDegrees, p.TimeClassification)).ToArray(), page.NextCursor, page.HasMore,
        TrackClassificationReferenceResponse.From(page.ClassificationReference));
}
