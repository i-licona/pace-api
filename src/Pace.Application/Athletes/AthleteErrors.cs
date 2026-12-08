using Pace.Application.Common;
namespace Pace.Application.Athletes;

public static class AthleteErrors
{
    public static readonly ApplicationError NotFound = new(ErrorKind.NotFound, "athlete_not_found");
    public static readonly ApplicationError AlreadyExists = new(ErrorKind.Conflict, "athlete_already_exists");
    public static readonly ApplicationError UsernameTaken = new(ErrorKind.Conflict, "username_already_taken");
    public static readonly ApplicationError RevisionRequired = new(ErrorKind.PreconditionRequired, "precondition_required");
    public static readonly ApplicationError ConcurrencyConflict = new(ErrorKind.PreconditionFailed, "athlete_concurrency_conflict");
    public static readonly ApplicationError InvalidRequest = new(ErrorKind.Validation, "invalid_request");
    public static readonly ApplicationError Unavailable = new(ErrorKind.Unavailable, "service_unavailable");
}
