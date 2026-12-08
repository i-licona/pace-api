using NetTopologySuite.Geometries;
namespace Pace.Infrastructure.Tracking.Persistence;

public sealed class TrackPointRow
{
    public Guid ActivityId { get; set; }
    public long SequenceNumber { get; set; }
    public Point Location { get; set; } = new(0, 0) { SRID = 4326 };
    public double? AltitudeMeters { get; set; }
    public double? AccuracyMeters { get; set; }
    public double? SpeedMetersPerSecond { get; set; }
    public double? HeadingDegrees { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public Guid FirstBatchId { get; set; }
}
