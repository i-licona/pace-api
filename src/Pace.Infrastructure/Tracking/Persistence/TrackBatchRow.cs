namespace Pace.Infrastructure.Tracking.Persistence;

public sealed class TrackBatchRow
{
    public Guid ActivityId { get; set; }
    public Guid BatchId { get; set; }
    public int PointCount { get; set; }
    public long FirstSequenceNumber { get; set; }
    public long LastSequenceNumber { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public short SemanticContractVersion { get; set; } = 1;
    public short OutcomeContractVersion { get; set; } = 1;
    public string Status { get; set; } = "Accepted";
}
