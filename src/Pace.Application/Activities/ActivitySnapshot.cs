using Pace.Domain.Activities;
namespace Pace.Application.Activities;

public sealed record ActivitySnapshot(Guid Id,string Status,DateTimeOffset StartedAtUtc,DateTimeOffset? FinishedAtUtc,
    long ElapsedTimeSeconds,long MovingTimeSeconds,long TotalPausedSeconds,DateTimeOffset CreatedAtUtc,DateTimeOffset UpdatedAtUtc,
    long LastSequenceNumber,DateTimeOffset CalculatedAtUtc,bool ProcessingPending)
{
    public static ActivitySnapshot From(RunningActivity activity,DateTimeOffset observation)
    {
        var time=activity.Observe(observation);
        return new(activity.Id,activity.Status.ToString(),activity.StartedAtUtc,activity.FinishedAtUtc,time.ElapsedTimeSeconds,time.MovingTimeSeconds,time.TotalPausedSeconds,
            activity.CreatedAtUtc,activity.UpdatedAtUtc,activity.LastSequenceNumber,time.CalculatedAtUtc,activity.Status==ActivityStatus.Processing);
    }
}
