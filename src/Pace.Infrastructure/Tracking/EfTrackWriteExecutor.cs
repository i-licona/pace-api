using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pace.Application.Activities;
using Pace.Application.Common;
using Pace.Application.Tracking;
using Pace.Infrastructure.Persistence;
using Pace.Infrastructure.Tracking.Persistence;

namespace Pace.Infrastructure.Tracking;

internal sealed class EfTrackWriteExecutor(IDbContextFactory<PaceDbContext> contexts,
    TrackingOperationContext operation, IActivityTrackingAccess activities,
    ITrackWriteRepository repository, TrackingPolicy policy) : ITrackWriteExecutor
{
    public async Task<Result<TrackWriteOutcome>> ExecuteAsync(Guid athleteId, Guid activityId,
        TrackOperationIdentity identity,
        Func<ActivityTrackingSnapshot, ITrackWriteRepository, CancellationToken, Task<Result<TrackWriteOutcome>>> action,
        CancellationToken ct)
    {
        CanonicalTrackRequest? evidence = null;
        try
        {
            await using var db = await contexts.CreateDbContextAsync(ct);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            using var binding = operation.Bind(db, athleteId, activityId, TrackingOperationMode.Write, identity);
            try
            {
                // The setting is validated numeric policy, never interpolated SQL supplied by the client.
                var timeout = policy.WriteLockTimeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) + "s";
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('lock_timeout', {timeout}, true)", ct);
                var owned = await activities.LockOwnedForTrackingAsync(athleteId, activityId, ct);
                if (!owned.IsSuccess) return Result<TrackWriteOutcome>.Failure(owned.Error!);
                var result = await action(owned.Value, repository, ct);
                if (!result.IsSuccess)
                {
                    await transaction.RollbackAsync(ct);
                    return result;
                }
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return result;
            }
            catch
            {
                evidence = operation.RecoveryEvidence;
                throw;
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        {
            ct.ThrowIfCancellationRequested();
            // This catch runs only after the bound scope, transaction and failed context were disposed.
            if (evidence is null || !Recoverable(error)) return Failure(Classify(error));
            return await RecoverAsync(athleteId, activityId, evidence, error, ct);
        }
    }

    private async Task<Result<TrackWriteOutcome>> RecoverAsync(Guid athleteId, Guid activityId,
        CanonicalTrackRequest evidence, Exception failure, CancellationToken ct)
    {
        try
        {
            await using var db = await contexts.CreateDbContextAsync(ct);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            using var binding = operation.Bind(db, athleteId, activityId, TrackingOperationMode.Read);
            var owner = await activities.ReadOwnedForTrackingAsync(athleteId, activityId, ct);
            if (!owner.IsSuccess) return Failure(owner.Error!);
            if (evidence is CanonicalTrackBatch batch)
            {
                var accepted = await EfTrackWriteRepository.ReadBatchAsync(db, activityId, batch.BatchId, ct);
                if (accepted is not null)
                    return accepted.Points.SequenceEqual(batch.Points)
                        ? Result<TrackWriteOutcome>.Success(new TrackBatchOutcome(activityId, batch.BatchId, accepted.AcceptedPointCount, true))
                        : Failure(TrackingErrors.BatchConflict);
                var pg = Postgres(failure);
                if (pg?.SqlState == PostgresErrorCodes.UniqueViolation && pg.ConstraintName == "pk_track_points")
                {
                    var positions = batch.Points.Select(p => p.SequenceNumber).ToArray();
                    var existing = await db.TrackPoints.AsNoTracking().Where(p => p.ActivityId == activityId && positions.Contains(p.SequenceNumber)).ToArrayAsync(ct);
                    var submitted = batch.Points.ToDictionary(p => p.SequenceNumber);
                    if (existing.Length == 0) return Failure(new(ErrorKind.Unexpected, "internal_error"));
                    return Failure(existing.Any(p => submitted[p.SequenceNumber] != TrackReceiptDecoder.Point(p))
                        ? TrackingErrors.PointConflict : TrackingErrors.ConcurrencyConflict);
                }
            }
            else if (evidence is CanonicalTrackCompletion completion)
            {
                var row = await db.TrackUploads.AsNoTracking().SingleOrDefaultAsync(x => x.ActivityId == activityId, ct);
                if (row is not null && row.Status == "Completed")
                {
                    var accepted = TrackReceiptDecoder.Upload(row);
                    return accepted.CompletionOperationId == completion.CompletionOperationId &&
                        accepted.ExpectedPointCount == completion.ExpectedPointCount && accepted.LastSequenceNumber == completion.LastSequenceNumber
                        ? Result<TrackWriteOutcome>.Success(new TrackCompletionOutcome(activityId, accepted.ReceivedPointCount, accepted.CompletedAtUtc!.Value, true))
                        : Failure(TrackingErrors.UploadCompleted);
                }
            }
            return Failure(Classify(failure));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        {
            ct.ThrowIfCancellationRequested();
            return Failure(Transient(error) ? new(ErrorKind.Unavailable, "service_unavailable") : new(ErrorKind.Unexpected, "internal_error"));
        }
    }

    private static Result<TrackWriteOutcome> Failure(ApplicationError error) => Result<TrackWriteOutcome>.Failure(error);
    private static IEnumerable<Exception> Chain(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException) yield return current;
    }
    private static PostgresException? Postgres(Exception error) => Chain(error).OfType<PostgresException>().FirstOrDefault();
    private static bool Transient(Exception error) => Chain(error).OfType<NpgsqlException>().Any(e => e.IsTransient);
    private static bool Recoverable(Exception error) => error is DbUpdateConcurrencyException || Transient(error) ||
        Postgres(error) is { SqlState: PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.DeadlockDetected } ||
        Postgres(error) is { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName:
            "pk_track_uploads" or "pk_track_batches" or "pk_track_points" or "pk_track_batch_points" };
    private static ApplicationError Classify(Exception error)
    {
        if (error is DbUpdateConcurrencyException ||
            Postgres(error) is { SqlState: PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.DeadlockDetected })
            return TrackingErrors.ConcurrencyConflict;
        if (Transient(error)) return new(ErrorKind.Unavailable, "service_unavailable");
        return new(ErrorKind.Unexpected, "internal_error");
    }
}
