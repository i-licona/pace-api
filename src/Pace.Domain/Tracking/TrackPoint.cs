namespace Pace.Domain.Tracking;

public sealed record TrackPoint
{
    public Guid ActivityId { get; }
    public long SequenceNumber { get; }
    public GeoCoordinate Coordinate { get; }
    public DateTimeOffset RecordedAtUtc { get; }
    public double? AltitudeMeters { get; }
    public double? AccuracyMeters { get; }
    public double? SpeedMetersPerSecond { get; }
    public double? HeadingDegrees { get; }

    public TrackPoint(Guid activityId, long sequenceNumber, GeoCoordinate coordinate, DateTimeOffset recordedAtUtc,
        double? altitudeMeters = null, double? accuracyMeters = null, double? speedMetersPerSecond = null, double? headingDegrees = null)
    {
        if (activityId == Guid.Empty || sequenceNumber <= 0) throw new TrackRuleException(TrackRule.Batch, "sequenceNumber");
        if (recordedAtUtc.UtcTicks % 10 != 0) throw new TrackRuleException(TrackRule.Timestamp, "recordedAtUtc");
        if (!Finite(altitudeMeters) || !Finite(accuracyMeters) || accuracyMeters < 0 ||
            !Finite(speedMetersPerSecond) || speedMetersPerSecond < 0 ||
            !Finite(headingDegrees) || headingDegrees < 0 || headingDegrees >= 360)
            throw new TrackRuleException(TrackRule.Batch, "metadata");
        ActivityId = activityId; SequenceNumber = sequenceNumber; Coordinate = coordinate;
        RecordedAtUtc = recordedAtUtc.ToUniversalTime();
        AltitudeMeters = Normalize(altitudeMeters); AccuracyMeters = Normalize(accuracyMeters);
        SpeedMetersPerSecond = Normalize(speedMetersPerSecond); HeadingDegrees = Normalize(headingDegrees);
    }
    private static bool Finite(double? value) => value is null || double.IsFinite(value.Value);
    private static double? Normalize(double? value) => value == 0 ? 0 : value;
}
