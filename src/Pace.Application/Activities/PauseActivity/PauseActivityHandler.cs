using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Application.Activities.PauseActivity;

public sealed class PauseActivityHandler(ActivityOperationCoordinator coordinator)
{
    public Task<Result<AcceptedActivityOutcome>> HandleAsync(PauseActivityCommand command,CancellationToken ct)=>
        coordinator.ExecuteAsync(new(ActivityOperationType.Pause,command.ActivityId,command.OperationId,command.SequenceNumber,command.OccurredAtUtc),ct);
}
