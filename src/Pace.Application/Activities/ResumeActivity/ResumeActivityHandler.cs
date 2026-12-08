using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Application.Activities.ResumeActivity;

public sealed class ResumeActivityHandler(ActivityOperationCoordinator coordinator)
{
    public Task<Result<AcceptedActivityOutcome>> HandleAsync(ResumeActivityCommand command,CancellationToken ct)=>
        coordinator.ExecuteAsync(new(ActivityOperationType.Resume,command.ActivityId,command.OperationId,command.SequenceNumber,command.OccurredAtUtc),ct);
}
