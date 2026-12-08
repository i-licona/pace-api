namespace Pace.Application.Tracking.UploadTrackBatch;

public sealed record TrackPointInput(long? SequenceNumber, double? Latitude, double? Longitude,
    DateTimeOffset? RecordedAtUtc, double? AltitudeMeters = null, double? AccuracyMeters = null,
    double? SpeedMetersPerSecond = null, double? HeadingDegrees = null);
public sealed record UploadTrackBatchCommand(Guid ActivityId, Guid? BatchId,
    IReadOnlyList<TrackPointInput>? Points, int? DeclaredPointCount = null);
