using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pace.Application.Activities;
using Pace.Application.Common;
using Pace.Domain.Activities;
using Pace.Infrastructure.Activities.Persistence;
using Pace.Infrastructure.Persistence;
namespace Pace.Infrastructure.Activities;

public sealed class EfActivityRepository(IDbContextFactory<PaceDbContext> factory):IActivityRepository
{
    private static readonly HashSet<string> KnownConstraints=new(StringComparer.Ordinal)
    {"pk_running_activities","ux_running_activities_nonterminal_athlete","pk_activity_lifecycle_operations","ux_activity_lifecycle_operations_sequence","ux_activity_pause_intervals_open","ux_activity_pause_intervals_opened_sequence"};
    private static bool IsTransient(Exception e)=>e is NpgsqlException{IsTransient:true}
        or InvalidOperationException{InnerException:NpgsqlException{IsTransient:true}}
        or DbUpdateException{InnerException:NpgsqlException{IsTransient:true}}
        or DbUpdateException{InnerException:InvalidOperationException{InnerException:NpgsqlException{IsTransient:true}}};
    private async Task<Result<T>> Read<T>(Func<PaceDbContext,Task<T>> read,CancellationToken ct)
    {
        try {await using var db=await factory.CreateDbContextAsync(ct);return Result<T>.Success(await read(db));}
        catch(Exception e)when(IsTransient(e)){return Result<T>.Failure(ActivityErrors.Unavailable);}
    }
    public Task<Result<RunningActivity?>> FindByOwnerAsync(Guid id,Guid athlete,CancellationToken ct)=>
        Read(db=>db.RunningActivities.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.AthleteId==athlete,ct),ct);
    public Task<Result<AcceptedActivityOperation?>> FindAcceptedAsync(Guid identity,Guid operation,CancellationToken ct)=>Read(async db=>
    {
        var row=await db.ActivityOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.IdentityId==identity&&x.OperationId==operation,ct);
        return row is null?null:ActivityOutcomeSerializer.FromRow(row);
    },ct);
    public Task<Result<bool>> ActivityIdExistsAsync(Guid id,CancellationToken ct)=>Read(db=>db.RunningActivities.AnyAsync(x=>x.Id==id,ct),ct);
    public Task<Result<bool>> HasActiveAsync(Guid athlete,CancellationToken ct)=>Read(db=>db.RunningActivities.AnyAsync(x=>x.AthleteId==athlete&&(x.Status==ActivityStatus.InProgress||x.Status==ActivityStatus.Paused),ct),ct);
    public Task<Result<AcceptedActivityOutcome>> SaveNewAsync(RunningActivity activity,AcceptedActivityOperation operation,CancellationToken ct)=>Save(activity,null,new(null,false),operation,ct);
    public Task<Result<AcceptedActivityOutcome>> SaveMutationAsync(RunningActivity activity,Guid originalVersion,ActivityChangeSet changes,AcceptedActivityOperation operation,CancellationToken ct)=>Save(activity,originalVersion,changes,operation,ct);
    private async Task<Result<AcceptedActivityOutcome>> Save(RunningActivity activity,Guid? original,ActivityChangeSet changes,AcceptedActivityOperation operation,CancellationToken ct)
    {
        try
        {
            try
            {
                await using var db=await factory.CreateDbContextAsync(ct);
                await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct);
                if(original is null)db.RunningActivities.Add(activity);
                else
                {
                    var entry=db.Attach(activity);entry.Property(x=>x.Version).OriginalValue=original.Value;
                    foreach(var name in new[]{nameof(RunningActivity.Status),nameof(RunningActivity.FinishedAtUtc),nameof(RunningActivity.DiscardedAtUtc),nameof(RunningActivity.LastOccurredAtUtc),nameof(RunningActivity.LastSequenceNumber),nameof(RunningActivity.Version),nameof(RunningActivity.ElapsedTimeSeconds),nameof(RunningActivity.MovingTimeSeconds),nameof(RunningActivity.TotalPausedSeconds),nameof(RunningActivity.ClosedPausedMicroseconds),nameof(RunningActivity.OpenPauseId),nameof(RunningActivity.OpenPauseStartedAtUtc),nameof(RunningActivity.UpdatedAtUtc)})entry.Property(name).IsModified=true;
                }
                if(changes.Interval is {} interval)
                {
                    var row=new ActivityPauseIntervalRow{Id=interval.Id,ActivityId=activity.Id,StartedAtUtc=interval.StartedAtUtc,OpenedSequenceNumber=interval.OpenedSequenceNumber,
                        EndedAtUtc=interval.EndedAtUtc,ClosedSequenceNumber=interval.ClosedSequenceNumber,ClosedBy=interval.ClosedBy?.ToString()};
                    if(interval.EndedAtUtc is null)db.ActivityPauses.Add(row);
                    else
                    {
                        var entry=db.Attach(row);
                        entry.Property(x=>x.EndedAtUtc).IsModified=true;entry.Property(x=>x.ClosedSequenceNumber).IsModified=true;entry.Property(x=>x.ClosedBy).IsModified=true;
                    }
                }
                db.ActivityOperations.Add(ActivityOutcomeSerializer.ToRow(operation));
                await db.SaveChangesAsync(ct);await transaction.CommitAsync(ct);
                return Result<AcceptedActivityOutcome>.Success(operation.Outcome(false));
            }
            catch(DbUpdateConcurrencyException e)when(e.Entries.Any(entry=>entry.Entity is RunningActivity))
            {return await Recover(operation,null,ct);}
            catch(DbUpdateException e)when(e.InnerException is PostgresException{SqlState:"23505"} pg&&pg.ConstraintName is {} name&&KnownConstraints.Contains(name))
            {return await Recover(operation,pg.ConstraintName,ct);}
        }
        catch(Exception e)when(IsTransient(e)){return Result<AcceptedActivityOutcome>.Failure(ActivityErrors.Unavailable);}
    }
    private async Task<Result<AcceptedActivityOutcome>> Recover(AcceptedActivityOperation operation,string? constraint,CancellationToken ct)
    {
        // The failed context/transaction has already been disposed before any recovery read.
        await using var db=await factory.CreateDbContextAsync(ct);
        var row=await db.ActivityOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.IdentityId==operation.IdentityId&&x.OperationId==operation.OperationId,ct);
        if(row is not null)
        {
            var prior=ActivityOutcomeSerializer.FromRow(row);
            return prior.Request==operation.Request?Result<AcceptedActivityOutcome>.Success(prior.Outcome(true)):Result<AcceptedActivityOutcome>.Failure(ActivityErrors.IdempotencyConflict);
        }
        if(constraint=="pk_activity_lifecycle_operations")throw new InvalidOperationException("Missing durable evidence for an accepted operation key.");
        if(operation.Request.Action!=ActivityOperationType.Start)
        {
            if(constraint is null or "ux_activity_lifecycle_operations_sequence" or "ux_activity_pause_intervals_open" or "ux_activity_pause_intervals_opened_sequence")
                return Result<AcceptedActivityOutcome>.Failure(ActivityErrors.ConcurrencyConflict);
            throw new InvalidOperationException("Unexpected constraint for a lifecycle update.");
        }
        if(await db.RunningActivities.AnyAsync(x=>x.Id==operation.Request.ActivityId,ct)||constraint=="pk_running_activities")return Result<AcceptedActivityOutcome>.Failure(ActivityErrors.IdentifierConflict);
        if(constraint=="ux_running_activities_nonterminal_athlete")return Result<AcceptedActivityOutcome>.Failure(ActivityErrors.ActiveExists);
        throw new InvalidOperationException("Missing durable evidence for an accepted operation conflict.");
    }
}
