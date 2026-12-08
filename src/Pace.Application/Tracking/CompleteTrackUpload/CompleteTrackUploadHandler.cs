using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Tracking;
namespace Pace.Application.Tracking.CompleteTrackUpload;

public sealed class CompleteTrackUploadHandler(ICurrentAthleteResolver resolver, ITrackWriteExecutor executor,
    CompleteTrackUploadValidator validator, TrackingPolicy policy, TimeProvider clock)
{
    public async Task<Result<TrackWriteOutcome>> HandleAsync(CompleteTrackUploadCommand command, CancellationToken ct)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            var result = await HandleCoreAsync(command, ct);
            TrackingTelemetry.Record("complete", result, started);
            return result;
        }
        catch (OperationCanceledException) { TrackingTelemetry.Record("complete", null, started); throw; }
    }
    private async Task<Result<TrackWriteOutcome>> HandleCoreAsync(CompleteTrackUploadCommand command, CancellationToken ct)
    {
        var actor = await resolver.ResolveAsync(ct);
        if (!actor.IsSuccess) return Result<TrackWriteOutcome>.Failure(actor.Error!);
        return await executor.ExecuteAsync(actor.Value.AthleteId, command.ActivityId,
            new(TrackOperationKind.Completion, command.CompletionOperationId ?? Guid.Empty), async (activity, repository, token) =>
            {
                var validation = await validator.ValidateAsync(command, token);
                if (!validation.IsValid) return Failure(new(ErrorKind.Validation, "validation_error",
                    validation.Errors.Select(e => new ValidationFailure(e.PropertyName, e.ErrorCode, e.ErrorMessage)).ToArray()));
                var manifest = new CompletionManifest(command.ActivityId, command.CompletionOperationId!.Value,
                    command.ExpectedPointCount!.Value, command.LastSequenceNumber!.Value);
                var now = clock.GetUtcNow().ToUniversalTime();
                now = new(now.UtcTicks - now.UtcTicks % 10, TimeSpan.Zero);
                var upload = await repository.LockOrCreateAsync(new CanonicalTrackCompletion(manifest.OperationId,
                    manifest.ExpectedPointCount, manifest.LastSequenceNumber), now, token);
                if (upload.Status == "Completed")
                    return upload.CompletionOperationId == manifest.OperationId && upload.ExpectedPointCount == manifest.ExpectedPointCount &&
                        upload.LastSequenceNumber == manifest.LastSequenceNumber
                        ? Result<TrackWriteOutcome>.Success(new TrackCompletionOutcome(command.ActivityId, upload.ReceivedPointCount, upload.CompletedAtUtc!.Value, true))
                        : Failure(TrackingErrors.UploadCompleted);
                if (!activity.CanCompleteUpload) return Failure(TrackingErrors.InvalidActivityState);
                var ranges = await repository.ReadMissingRangesAsync(policy.MaxMissingRanges + 1, token);
                try
                {
                    var domain = new TrackUpload(command.ActivityId, upload.ReceivedPointCount, upload.HighestReceivedSequence, false);
                    var completed = domain.PlanCompletion(manifest, ranges.Count != 0,
                        new(activity.StartedAtUtc, activity.FinishedAtUtc), now);
                    var next = upload with
                    {
                        Status = "Completed", Version = completed.Version, CompletedAtUtc = completed.CompletedAtUtc,
                        CompletionOperationId = manifest.OperationId, ExpectedPointCount = manifest.ExpectedPointCount,
                        LastSequenceNumber = manifest.LastSequenceNumber, CompletionSemanticVersion = 1, CompletionOutcomeVersion = 1,
                        FinalStartedAtUtc = completed.FinalBounds.StartedAtUtc, FinalFinishedAtUtc = completed.FinalBounds.FinishedAtUtc,
                        FinalToleranceSeconds = completed.FinalBounds.ToleranceSeconds
                    };
                    await repository.StageCompletionAsync(next, token);
                    return Result<TrackWriteOutcome>.Success(new TrackCompletionOutcome(command.ActivityId, completed.ReceivedPointCount, now, false));
                }
                catch (TrackRuleException rule) when (rule.Rule == TrackRule.Incomplete)
                {
                    var feedback = ranges.Where(r => r.From <= manifest.LastSequenceNumber)
                        .Select(r => new TrackSequenceRange(r.From, Math.Min(r.To, manifest.LastSequenceNumber))).ToList();
                    if (manifest.LastSequenceNumber > upload.HighestReceivedSequence)
                        feedback.Add(new(upload.HighestReceivedSequence + 1, manifest.LastSequenceNumber));
                    return Failure(TrackingErrors.Incomplete(new(feedback.Take(policy.MaxMissingRanges).ToArray(),
                        feedback.Count > policy.MaxMissingRanges, upload.ReceivedPointCount, upload.HighestReceivedSequence,
                        manifest.ExpectedPointCount, manifest.LastSequenceNumber)));
                }
            }, ct);
    }
    private static Result<TrackWriteOutcome> Failure(ApplicationError error) => Result<TrackWriteOutcome>.Failure(error);
}
