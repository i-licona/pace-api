using Pace.Domain.Activities;
namespace Pace.Application.Activities;

public sealed record ActivityOperationIdentity(Guid ActivityId,ActivityOperationType Action,long SequenceNumber,DateTimeOffset OccurredAtUtc);
public sealed record AcceptedActivityOperation(Guid IdentityId,Guid OperationId,ActivityOperationIdentity Request,DateTimeOffset ReceivedAtUtc,
    bool LongGapDetected,ActivitySnapshot Snapshot,Guid VersionAfter)
{
    public AcceptedActivityOutcome Outcome(bool replay)=>new(Request.Action,Snapshot,replay);
}
public sealed record AcceptedActivityOutcome(ActivityOperationType Action,ActivitySnapshot Snapshot,bool IsReplay);
public sealed record ActivityOperationInput(ActivityOperationType Action,Guid? ActivityId,Guid? OperationId,long? SequenceNumber,DateTimeOffset? OccurredAtUtc,
    DateTimeOffset ReceivedAtUtc=default);
