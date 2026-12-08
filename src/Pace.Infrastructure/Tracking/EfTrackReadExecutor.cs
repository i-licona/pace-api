using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pace.Application.Activities;
using Pace.Application.Common;
using Pace.Application.Tracking;
using Pace.Infrastructure.Persistence;

namespace Pace.Infrastructure.Tracking;

internal sealed class EfTrackReadExecutor(IDbContextFactory<PaceDbContext> contexts,
    TrackingOperationContext operation, IActivityTrackingAccess activities,
    ITrackReadRepository repository) : ITrackReadExecutor
{
    public async Task<Result<T>> ExecuteAsync<T>(Guid athleteId, Guid activityId,
        Func<ActivityTrackingSnapshot, ITrackReadRepository, CancellationToken, Task<Result<T>>> action, CancellationToken ct)
    {
        try
        {
            await using var db = await contexts.CreateDbContextAsync(ct);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            using var binding = operation.Bind(db, athleteId, activityId, TrackingOperationMode.Read);
            var owned = await activities.ReadOwnedForTrackingAsync(athleteId, activityId, ct);
            if (!owned.IsSuccess) return Result<T>.Failure(owned.Error!);
            return await action(owned.Value, repository, ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        {
            ct.ThrowIfCancellationRequested();
            for (Exception? current = error; current is not null; current = current.InnerException)
                if (current is NpgsqlException { IsTransient: true })
                    return Result<T>.Failure(new(ErrorKind.Unavailable, "service_unavailable"));
            return Result<T>.Failure(new(ErrorKind.Unexpected, "internal_error"));
        }
    }
}
