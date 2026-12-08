namespace Pace.Domain.Tracking;

public enum TrackRule { Coordinates, Timestamp, Batch, PointConflict, UploadCompleted, Incomplete }
public sealed class TrackRuleException(TrackRule rule, string field) : ArgumentException("The tracking rule was not satisfied.")
{
    public TrackRule Rule { get; } = rule;
    public string Field { get; } = field;
}
