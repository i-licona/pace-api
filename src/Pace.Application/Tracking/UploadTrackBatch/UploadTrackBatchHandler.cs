using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Tracking;

namespace Pace.Application.Tracking.UploadTrackBatch;

public sealed class UploadTrackBatchHandler(ICurrentAthleteResolver resolver, ITrackWriteExecutor executor,
    UploadTrackBatchValidator validator, TrackingPolicy policy, TimeProvider clock)
{
    public async Task<Result<TrackWriteOutcome>> HandleAsync(UploadTrackBatchCommand command, CancellationToken ct)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            var result = await HandleCoreAsync(command, ct);
            TrackingTelemetry.Record("batch", result, started);
            return result;
        }
        catch (OperationCanceledException) { TrackingTelemetry.Record("batch", null, started); throw; }
    }
    private async Task<Result<TrackWriteOutcome>> HandleCoreAsync(UploadTrackBatchCommand command, CancellationToken ct)
    {
        var actor = await resolver.ResolveAsync(ct);
        if (!actor.IsSuccess) return Result<TrackWriteOutcome>.Failure(actor.Error!);
        return await executor.ExecuteAsync(actor.Value.AthleteId, command.ActivityId,
            new(TrackOperationKind.Batch, command.BatchId ?? Guid.Empty), async (activity, repository, token) =>
            {
                var validation = await validator.ValidateAsync(command, token);
                if (!validation.IsValid)
                {
                    var failures = validation.Errors.Select(f => new ValidationFailure(f.PropertyName, f.ErrorCode, f.ErrorMessage)).ToArray();
                    var code = failures.Any(f => f.Code == "track_batch_too_large") ? "track_batch_too_large"
                        : failures.Any(f => f.Code == "invalid_gps_coordinates") ? "invalid_gps_coordinates"
                        : failures.Any(f => f.Code == "invalid_gps_timestamp") ? "invalid_gps_timestamp" : "invalid_track_batch";
                    return Failure(new(ErrorKind.Validation, code, failures));
                }
                var batch = new TrackBatch(command.ActivityId, command.BatchId!.Value,
                    command.Points!.Select(p => new TrackPoint(command.ActivityId, p.SequenceNumber!.Value,
                        new(p.Latitude!.Value, p.Longitude!.Value), p.RecordedAtUtc!.Value,
                        p.AltitudeMeters, p.AccuracyMeters, p.SpeedMetersPerSecond, p.HeadingDegrees)));
                var canonical = Array.AsReadOnly(batch.Points.Select(Snapshot).ToArray());
                var now = clock.GetUtcNow().ToUniversalTime();
                now = new(now.UtcTicks - now.UtcTicks % 10, TimeSpan.Zero);
                var upload = await repository.LockOrCreateAsync(new CanonicalTrackBatch(batch.BatchId, canonical), now, token);
                var accepted = await repository.FindAcceptedBatchAsync(batch.BatchId, token);
                if (accepted is not null)
                    return accepted.Points.SequenceEqual(canonical)
                        ? Result<TrackWriteOutcome>.Success(new TrackBatchOutcome(command.ActivityId, batch.BatchId, accepted.AcceptedPointCount, true))
                        : Failure(TrackingErrors.BatchConflict);
                if (!activity.CanReceiveNewPoints) return Failure(TrackingErrors.InvalidActivityState);
                if (upload.Status == "Completed") return Failure(TrackingErrors.UploadCompleted);
                if (batch.Points.Count > policy.MaxBatchPoints) return Failure(TrackingErrors.BatchTooLarge);
                var context = await repository.LoadBatchContextAsync(batch.Points.Select(p => p.SequenceNumber).ToArray(), token);
                try
                {
                    var root = new TrackUpload(command.ActivityId, upload.ReceivedPointCount, upload.HighestReceivedSequence, false);
                    var changes = root.PlanBatch(batch, context.ExistingPoints.Select(p => Point(command.ActivityId, p)).ToArray(),
                        context.Neighbors.Select(p => Point(command.ActivityId, p)).ToArray(),
                        context.TouchedGaps.Select(g => new MissingSequenceRange(g.From, g.To)).ToArray(),
                        new(activity.StartedAtUtc, activity.FinishedAtUtc), now);
                    var next = upload with { ReceivedPointCount = changes.ReceivedPointCount,
                        HighestReceivedSequence = changes.HighestReceivedSequence, LastReceivedAtUtc = now, Version = changes.Version };
                    await repository.StageBatchAsync(new(next, batch.BatchId, canonical,
                        changes.NewPoints.Select(Snapshot).ToArray(), changes.RemovedGaps.Select(g => new TrackSequenceRange(g.From, g.To)).ToArray(),
                        changes.AddedGaps.Select(g => new TrackSequenceRange(g.From, g.To)).ToArray(), now), token);
                    return Result<TrackWriteOutcome>.Success(new TrackBatchOutcome(command.ActivityId, batch.BatchId, canonical.Count, false, changes.NewPoints.Count));
                }
                catch (TrackRuleException rule)
                {
                    if (rule.Rule == TrackRule.PointConflict) return Failure(TrackingErrors.PointConflict);
                    if (rule.Rule == TrackRule.UploadCompleted) return Failure(TrackingErrors.UploadCompleted);
                    var code = rule.Rule == TrackRule.Timestamp ? "invalid_gps_timestamp" : "invalid_track_batch";
                    return Failure(new(ErrorKind.Validation, code, [new(rule.Field, code, "The observation conflicts with the permitted tracking rules.")]));
                }
            }, ct);
    }
    private static Result<TrackWriteOutcome> Failure(ApplicationError error) => Result<TrackWriteOutcome>.Failure(error);
    private static TrackPointSnapshot Snapshot(TrackPoint point) => new(point.SequenceNumber, point.Coordinate.Latitude,
        point.Coordinate.Longitude, point.RecordedAtUtc, point.AltitudeMeters, point.AccuracyMeters, point.SpeedMetersPerSecond, point.HeadingDegrees);
    private static TrackPoint Point(Guid activity, TrackPointSnapshot point) => new(activity, point.SequenceNumber,
        new(point.Latitude, point.Longitude), point.RecordedAtUtc, point.AltitudeMeters, point.AccuracyMeters, point.SpeedMetersPerSecond, point.HeadingDegrees);
}
