namespace Pace.Domain.Tracking;

public sealed class TrackBatch
{
    public Guid ActivityId { get; }
    public Guid BatchId { get; }
    public IReadOnlyList<TrackPoint> Points { get; }
    public TrackBatch(Guid activityId, Guid batchId, IEnumerable<TrackPoint> points)
    {
        if (activityId == Guid.Empty || batchId == Guid.Empty || points is null)
            throw new TrackRuleException(TrackRule.Batch, "batchId");
        var bounded = points.Take(101).ToArray();
        if (bounded.Length is < 1 or > 100 || bounded.Any(p => p is null || p.ActivityId != activityId) ||
            bounded.Select(p => p.SequenceNumber).Distinct().Count() != bounded.Length)
            throw new TrackRuleException(TrackRule.Batch, "points");
        ActivityId = activityId; BatchId = batchId;
        Points = Array.AsReadOnly(bounded.OrderBy(p => p.SequenceNumber).ToArray());
    }
}
