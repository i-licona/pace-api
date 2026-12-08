namespace Pace.Domain.Tracking;

public sealed record CompletionManifest
{
    public Guid ActivityId { get; }
    public Guid OperationId { get; }
    public long ExpectedPointCount { get; }
    public long LastSequenceNumber { get; }
    public CompletionManifest(Guid activityId, Guid operationId, long expectedPointCount, long lastSequenceNumber)
    {
        if (activityId == Guid.Empty || operationId == Guid.Empty || expectedPointCount < 0 ||
            lastSequenceNumber < 0 || expectedPointCount != lastSequenceNumber)
            throw new TrackRuleException(TrackRule.Batch, "manifest");
        ActivityId = activityId; OperationId = operationId; ExpectedPointCount = expectedPointCount; LastSequenceNumber = lastSequenceNumber;
    }
}
public sealed record TrackCompletionChangeSet(CompletionManifest Manifest, long ReceivedPointCount,
    DateTimeOffset CompletedAtUtc, TrackActivityBounds FinalBounds, Guid Version);
