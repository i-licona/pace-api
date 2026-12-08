namespace Pace.Application.Activities.StartActivity;
public sealed record StartActivityCommand(Guid? ActivityId,Guid? OperationId,long? SequenceNumber,DateTimeOffset? StartedAtUtc);
