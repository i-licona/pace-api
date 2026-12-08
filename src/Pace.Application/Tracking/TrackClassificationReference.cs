using Pace.Application.Activities;
namespace Pace.Application.Tracking;

public sealed record TrackClassificationReference(DateTimeOffset StartedAtUtc, DateTimeOffset? FinishedAtUtc,
    int ToleranceSeconds, bool IsFinal)
{
    public static TrackClassificationReference From(ActivityTrackingSnapshot activity, TrackUploadSnapshot? upload) =>
        upload is { Status: "Completed" }
            ? new(upload.FinalStartedAtUtc!.Value, upload.FinalFinishedAtUtc, upload.FinalToleranceSeconds!.Value, true)
            : new(activity.StartedAtUtc, activity.FinishedAtUtc, 5, activity.FinishedAtUtc is not null);
}
