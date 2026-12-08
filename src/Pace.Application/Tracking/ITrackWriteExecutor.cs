using Pace.Application.Activities;
using Pace.Application.Common;
namespace Pace.Application.Tracking;

public interface ITrackWriteExecutor
{
    Task<Result<TrackWriteOutcome>> ExecuteAsync(Guid athleteId, Guid activityId,
        TrackOperationIdentity identity,
        Func<ActivityTrackingSnapshot, ITrackWriteRepository, CancellationToken, Task<Result<TrackWriteOutcome>>> action,
        CancellationToken ct);
}
