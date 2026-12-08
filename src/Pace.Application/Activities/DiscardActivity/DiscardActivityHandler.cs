using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Application.Activities.DiscardActivity;

public sealed class DiscardActivityHandler(ActivityOperationCoordinator coordinator)
{
    public Task<Result<AcceptedActivityOutcome>> HandleAsync(DiscardActivityCommand command,CancellationToken ct)=>
        coordinator.ExecuteAsync(new(ActivityOperationType.Discard,command.ActivityId,command.OperationId,command.SequenceNumber,command.OccurredAtUtc),ct);
}
