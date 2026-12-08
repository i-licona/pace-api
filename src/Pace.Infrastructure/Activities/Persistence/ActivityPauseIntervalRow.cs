namespace Pace.Infrastructure.Activities.Persistence;

public sealed class ActivityPauseIntervalRow
{
    public Guid Id {get;set;}
    public Guid ActivityId {get;set;}
    public DateTimeOffset StartedAtUtc {get;set;}
    public DateTimeOffset? EndedAtUtc {get;set;}
    public long OpenedSequenceNumber {get;set;}
    public long? ClosedSequenceNumber {get;set;}
    public string? ClosedBy {get;set;}
}
