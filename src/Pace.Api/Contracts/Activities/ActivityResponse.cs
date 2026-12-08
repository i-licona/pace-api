using Pace.Application.Activities;
namespace Pace.Api.Contracts.Activities;

public sealed record ActivityResponse(Guid Id,string Status,DateTimeOffset StartedAtUtc,DateTimeOffset? FinishedAtUtc,
    long ElapsedTimeSeconds,long MovingTimeSeconds,long TotalPausedSeconds,DateTimeOffset CreatedAtUtc,DateTimeOffset UpdatedAtUtc,
    long LastSequenceNumber,DateTimeOffset CalculatedAtUtc,bool ProcessingPending)
{
    public static ActivityResponse From(ActivitySnapshot value)=>new(value.Id,value.Status,value.StartedAtUtc,value.FinishedAtUtc,value.ElapsedTimeSeconds,value.MovingTimeSeconds,value.TotalPausedSeconds,
        value.CreatedAtUtc,value.UpdatedAtUtc,value.LastSequenceNumber,value.CalculatedAtUtc,value.ProcessingPending);
}
