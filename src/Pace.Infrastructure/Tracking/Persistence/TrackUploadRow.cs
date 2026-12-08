namespace Pace.Infrastructure.Tracking.Persistence;

public sealed class TrackUploadRow
{
    public Guid ActivityId { get; set; }
    public string Status { get; set; } = "Receiving";
    public long ReceivedPointCount { get; set; }
    public long HighestReceivedSequence { get; set; }
    public DateTimeOffset? LastReceivedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid Version { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? CompletionOperationId { get; set; }
    public long? ExpectedPointCount { get; set; }
    public long? LastSequenceNumber { get; set; }
    public short? CompletionSemanticVersion { get; set; }
    public short? CompletionOutcomeVersion { get; set; }
    public DateTimeOffset? FinalStartedAtUtc { get; set; }
    public DateTimeOffset? FinalFinishedAtUtc { get; set; }
    public int? FinalToleranceSeconds { get; set; }
}
