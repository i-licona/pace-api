using Pace.Application.Tracking.UploadTrackBatch;
namespace Pace.Api.Contracts.Tracking;

public sealed record TrackPointRequest(long? SequenceNumber, double? Latitude, double? Longitude,
    DateTimeOffset? RecordedAtUtc, double? AltitudeMeters = null, double? AccuracyMeters = null,
    double? SpeedMetersPerSecond = null, double? HeadingDegrees = null)
{
    public TrackPointInput ToInput() => new(SequenceNumber, Latitude, Longitude, RecordedAtUtc,
        AltitudeMeters, AccuracyMeters, SpeedMetersPerSecond, HeadingDegrees);
}
