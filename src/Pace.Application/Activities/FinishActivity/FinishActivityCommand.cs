namespace Pace.Application.Activities.FinishActivity;
public sealed record FinishActivityCommand(Guid? ActivityId,Guid? OperationId,long? SequenceNumber,DateTimeOffset? OccurredAtUtc);
