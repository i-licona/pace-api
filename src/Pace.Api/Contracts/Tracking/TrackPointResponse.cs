namespace Pace.Api.Contracts.Tracking;
public sealed record TrackPointResponse(long SequenceNumber, double Latitude, double Longitude, DateTimeOffset RecordedAtUtc,
    double? AltitudeMeters, double? AccuracyMeters, double? SpeedMetersPerSecond, double? HeadingDegrees, string TimeClassification);
