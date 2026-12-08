namespace Pace.Infrastructure.Activities.Persistence;

public sealed class ActivityLifecycleOperationRow
{
    public Guid IdentityId {get;set;}
    public Guid OperationId {get;set;}
    public Guid ActivityId {get;set;}
    public long SequenceNumber {get;set;}
    public string OperationType {get;set;}=null!;
    public DateTimeOffset OccurredAtUtc {get;set;}
    public DateTimeOffset ReceivedAtUtc {get;set;}
    public short SemanticContractVersion {get;set;}=1;
    public bool LongGapDetected {get;set;}
    public short OutcomeContractVersion {get;set;}=1;
    public string OutcomeKind {get;set;}=null!;
    public string OutcomeSnapshot {get;set;}=null!;
    public Guid VersionAfter {get;set;}
}
