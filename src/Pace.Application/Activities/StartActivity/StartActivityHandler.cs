using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Application.Activities.StartActivity;

public sealed class StartActivityHandler(ActivityOperationCoordinator coordinator)
{
    public Task<Result<AcceptedActivityOutcome>> HandleAsync(StartActivityCommand command,CancellationToken ct)=>
        coordinator.ExecuteAsync(new(ActivityOperationType.Start,command.ActivityId,command.OperationId,command.SequenceNumber,command.StartedAtUtc),ct);
}
