using Pace.Application.Common;
namespace Pace.Application.Tracking;

public static class TrackingErrors
{
    public static ApplicationError BatchConflict => new(ErrorKind.Conflict, "track_batch_conflict");
    public static ApplicationError PointConflict => new(ErrorKind.Conflict, "track_point_conflict");
    public static ApplicationError UploadCompleted => new(ErrorKind.Conflict, "track_upload_already_completed");
    public static ApplicationError ConcurrencyConflict => new(ErrorKind.Conflict, "track_concurrency_conflict");
    public static ApplicationError InvalidActivityState => new(ErrorKind.Conflict, "invalid_activity_state");
    public static ApplicationError BatchTooLarge => new(ErrorKind.Validation, "track_batch_too_large");
    public static ApplicationError InvalidCoordinates(IReadOnlyList<ValidationFailure> failures) => new(ErrorKind.Validation, "invalid_gps_coordinates", failures);
    public static ApplicationError InvalidTimestamp(IReadOnlyList<ValidationFailure> failures) => new(ErrorKind.Validation, "invalid_gps_timestamp", failures);
    public static ApplicationError InvalidBatch(IReadOnlyList<ValidationFailure> failures) => new(ErrorKind.Validation, "invalid_track_batch", failures);
    public static ApplicationError Incomplete(TrackIncompleteDetails details) => new(ErrorKind.Conflict, "track_incomplete", Details: details);
}
