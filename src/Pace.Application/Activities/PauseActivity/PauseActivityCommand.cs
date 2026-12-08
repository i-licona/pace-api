namespace Pace.Application.Activities.PauseActivity;
public sealed record PauseActivityCommand(Guid? ActivityId,Guid? OperationId,long? SequenceNumber,DateTimeOffset? OccurredAtUtc);
