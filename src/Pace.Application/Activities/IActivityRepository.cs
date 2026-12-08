using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Application.Activities;

public interface IActivityRepository
{
    Task<Result<RunningActivity?>> FindByOwnerAsync(Guid id,Guid athlete,CancellationToken ct);
    Task<Result<AcceptedActivityOperation?>> FindAcceptedAsync(Guid identity,Guid operation,CancellationToken ct);
    Task<Result<bool>> ActivityIdExistsAsync(Guid id,CancellationToken ct);
    Task<Result<bool>> HasActiveAsync(Guid athlete,CancellationToken ct);
    Task<Result<AcceptedActivityOutcome>> SaveNewAsync(RunningActivity activity,AcceptedActivityOperation operation,CancellationToken ct);
    Task<Result<AcceptedActivityOutcome>> SaveMutationAsync(RunningActivity activity,Guid originalVersion,ActivityChangeSet changes,AcceptedActivityOperation operation,CancellationToken ct);
}
