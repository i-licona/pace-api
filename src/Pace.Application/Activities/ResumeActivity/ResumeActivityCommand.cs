namespace Pace.Application.Activities.ResumeActivity;
public sealed record ResumeActivityCommand(Guid? ActivityId,Guid? OperationId,long? SequenceNumber,DateTimeOffset? OccurredAtUtc);
