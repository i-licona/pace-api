using Pace.Application.Common;
namespace Pace.Application.Activities;

/// <summary>Activities-owned access executed within the caller's bound tracking transaction.</summary>
public interface IActivityTrackingAccess
{
    Task<Result<ActivityTrackingSnapshot>> LockOwnedForTrackingAsync(Guid athleteId, Guid activityId, CancellationToken ct);
    Task<Result<ActivityTrackingSnapshot>> ReadOwnedForTrackingAsync(Guid athleteId, Guid activityId, CancellationToken ct);
}
