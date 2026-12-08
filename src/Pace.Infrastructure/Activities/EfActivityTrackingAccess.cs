using Microsoft.EntityFrameworkCore;
using Pace.Application.Activities;
using Pace.Application.Common;
using Pace.Domain.Activities;
using Pace.Infrastructure.Persistence;
namespace Pace.Infrastructure.Activities;

internal sealed class EfActivityTrackingAccess(TrackingOperationContext operation) : IActivityTrackingAccess
{
    public Task<Result<ActivityTrackingSnapshot>> LockOwnedForTrackingAsync(Guid athleteId, Guid activityId, CancellationToken ct) =>
        FindAsync(athleteId, activityId, true, ct);
    public Task<Result<ActivityTrackingSnapshot>> ReadOwnedForTrackingAsync(Guid athleteId, Guid activityId, CancellationToken ct) =>
        FindAsync(athleteId, activityId, false, ct);

    private async Task<Result<ActivityTrackingSnapshot>> FindAsync(Guid athleteId, Guid activityId, bool write, CancellationToken ct)
    {
        var db = operation.Require(athleteId, activityId, write);
        var owned = write
            ? db.RunningActivities.FromSqlInterpolated($"SELECT * FROM activities.running_activities WHERE id = {activityId} AND athlete_id = {athleteId} FOR SHARE")
            : db.RunningActivities.Where(x => x.Id == activityId && x.AthleteId == athleteId);
        var row = await owned.AsNoTracking().SingleOrDefaultAsync(ct);
        return row is null ? Result<ActivityTrackingSnapshot>.Failure(ActivityErrors.NotFound)
            : Result<ActivityTrackingSnapshot>.Success(new(row.Id, row.AthleteId,
                row.Status is ActivityStatus.InProgress or ActivityStatus.Paused or ActivityStatus.Processing,
                row.Status == ActivityStatus.Processing, row.StartedAtUtc, row.FinishedAtUtc, row.Version));
    }
}
