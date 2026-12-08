namespace Pace.Application.Common;

public enum ErrorKind { Validation, NotFound, Conflict, Forbidden, RuleViolation, Unavailable, Unexpected, PreconditionRequired, PreconditionFailed }
public sealed record ValidationFailure(string Field, string Code, string Message);
public abstract record ApplicationErrorDetails;
public sealed record ApplicationError(ErrorKind Kind, string Code, IReadOnlyList<ValidationFailure>? Failures = null, ApplicationErrorDetails? Details = null);
