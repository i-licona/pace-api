using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Tracking;
namespace Pace.Application.Tracking.GetActivityTrack;
public sealed class GetActivityTrackHandler(ICurrentAthleteResolver resolver, ITrackReadExecutor executor,
    ITrackCursorCodec cursors, GetActivityTrackValidator validator)
{
    public async Task<Result<ActivityTrackPage>> HandleAsync(GetActivityTrackQuery query, CancellationToken ct)
    {
        var actor = await resolver.ResolveAsync(ct);
        if (!actor.IsSuccess) return Result<ActivityTrackPage>.Failure(actor.Error!);
        return await executor.ExecuteAsync(actor.Value.AthleteId, query.ActivityId, async (activity, repository, token) =>
        {
            var validation = await validator.ValidateAsync(query, token);
            if (!validation.IsValid) return Result<ActivityTrackPage>.Failure(new(ErrorKind.Validation, "validation_error",
                validation.Errors.Select(e => new ValidationFailure(e.PropertyName, e.ErrorCode, e.ErrorMessage)).ToArray()));
            long after = 0;
            if (query.Cursor is not null)
            {
                var cursor = cursors.Decode(query.Cursor, actor.Value, query.ActivityId);
                if (!cursor.IsSuccess) return Result<ActivityTrackPage>.Failure(cursor.Error!);
                after = cursor.Value;
            }
            var upload = await repository.ReadUploadAsync(token);
            var reference = TrackClassificationReference.From(activity, upload);
            var bounds = new TrackActivityBounds(reference.StartedAtUtc, reference.FinishedAtUtc, reference.ToleranceSeconds);
            var limit = query.Limit ?? 100;
            var points = await repository.ReadPointsAsync(after, limit + 1, token);
            var items = points.Take(limit).Select(p => new ClassifiedTrackPoint(p, bounds.Classify(p.RecordedAtUtc).ToString())).ToArray();
            var more = points.Count > limit;
            return Result<ActivityTrackPage>.Success(new(query.ActivityId, items,
                more ? cursors.Encode(actor.Value, query.ActivityId, items[^1].Observation.SequenceNumber) : null, more, reference));
        }, ct);
    }
}
