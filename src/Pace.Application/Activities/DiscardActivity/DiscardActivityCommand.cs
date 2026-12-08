namespace Pace.Application.Activities.DiscardActivity;
public sealed record DiscardActivityCommand(Guid? ActivityId,Guid? OperationId,long? SequenceNumber,DateTimeOffset? OccurredAtUtc);
