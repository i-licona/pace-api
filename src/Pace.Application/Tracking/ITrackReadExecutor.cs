using Pace.Application.Activities;
using Pace.Application.Common;
namespace Pace.Application.Tracking;

public interface ITrackReadExecutor
{
    Task<Result<T>> ExecuteAsync<T>(Guid athleteId, Guid activityId,
        Func<ActivityTrackingSnapshot, ITrackReadRepository, CancellationToken, Task<Result<T>>> action,
        CancellationToken ct);
}
