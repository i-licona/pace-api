using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Application.Activities.FinishActivity;

public sealed class FinishActivityHandler(ActivityOperationCoordinator coordinator)
{
    public Task<Result<AcceptedActivityOutcome>> HandleAsync(FinishActivityCommand command,CancellationToken ct)=>
        coordinator.ExecuteAsync(new(ActivityOperationType.Finish,command.ActivityId,command.OperationId,command.SequenceNumber,command.OccurredAtUtc),ct);
}
