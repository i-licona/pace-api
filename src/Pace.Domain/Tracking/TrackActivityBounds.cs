namespace Pace.Domain.Tracking;

public enum TrackTimeClassification { PendingFinalInterval, WithinFinalInterval, OutsideFinalInterval }
public sealed record TrackActivityBounds
{
    public DateTimeOffset StartedAtUtc { get; }
    public DateTimeOffset? FinishedAtUtc { get; }
    public int ToleranceSeconds { get; }
    public TrackActivityBounds(DateTimeOffset startedAtUtc, DateTimeOffset? finishedAtUtc, int toleranceSeconds = 5)
    {
        if (toleranceSeconds != 5 || startedAtUtc.UtcTicks % 10 != 0 ||
            finishedAtUtc is {} end && (end.UtcTicks % 10 != 0 || end < startedAtUtc))
            throw new InvalidOperationException("Invalid activity bounds for tracking.");
        StartedAtUtc = startedAtUtc.ToUniversalTime(); FinishedAtUtc = finishedAtUtc?.ToUniversalTime();
        ToleranceSeconds = toleranceSeconds;
    }
    public bool Contains(DateTimeOffset recorded) =>
        StartedAtUtc.UtcTicks - recorded.UtcTicks <= (long)ToleranceSeconds * TimeSpan.TicksPerSecond &&
        (FinishedAtUtc is null || recorded.UtcTicks - FinishedAtUtc.Value.UtcTicks <= (long)ToleranceSeconds * TimeSpan.TicksPerSecond);
    public TrackTimeClassification Classify(DateTimeOffset recorded) => FinishedAtUtc is null
        ? TrackTimeClassification.PendingFinalInterval
        : Contains(recorded) ? TrackTimeClassification.WithinFinalInterval : TrackTimeClassification.OutsideFinalInterval;
}
