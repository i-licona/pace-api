namespace Pace.Infrastructure.Tracking.Persistence;

public sealed class TrackBatchPointRow
{
    public Guid ActivityId { get; set; }
    public Guid BatchId { get; set; }
    public long SequenceNumber { get; set; }
}
