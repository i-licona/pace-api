namespace Pace.Infrastructure.Tracking.Persistence;

public sealed class TrackMissingRangeRow
{
    public Guid ActivityId { get; set; }
    public long FromSequence { get; set; }
    public long ToSequence { get; set; }
}
