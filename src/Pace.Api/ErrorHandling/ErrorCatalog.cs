using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Pace.Application.Common;
namespace Pace.Api.ErrorHandling;

public sealed record ErrorDescriptor(int Status, string Code, string Title, string Detail);
public static class ErrorCatalog
{
    public static ErrorDescriptor Status(int status) => status switch
    {
        400 => new(400, "invalid_request", "Invalid request", "The request could not be read."),
        401 => new(401, "authentication_required", "Authentication required", "Provide a valid user access token."),
        403 => new(403, "access_denied", "Access denied", "You do not have permission for this operation."),
        404 => new(404, "endpoint_not_found", "Endpoint not found", "The requested endpoint does not exist."),
        405 => new(405, "method_not_allowed", "Method not allowed", "This HTTP method is not supported."),
        413 => new(413, "payload_too_large", "Payload too large", "The request is too large."),
        415 => new(415, "unsupported_media_type", "Unsupported media type", "Use a supported request content type."),
        429 => new(429, "rate_limit_exceeded", "Request limit exceeded", "Try again later."),
        503 => new(503, "service_unavailable", "Service temporarily unavailable", "The service is temporarily unavailable."),
        500 => new(500, "internal_error", "Unexpected server error", "The request could not be completed."),
        _ => new(status, "http_error", "Request failed", ReasonPhrases.GetReasonPhrase(status))
    };
    public static ErrorDescriptor Application(ApplicationError error) => (error.Kind, error.Code) switch
    {
        (ErrorKind.Validation, "invalid_gps_coordinates" or "invalid_gps_timestamp" or "invalid_track_batch") => new(422, error.Code, "Tracking validation failed", "Correct the indicated fields."),
        (ErrorKind.Validation, "track_batch_too_large") => new(413, error.Code, "Track batch too large", "Reduce the number of points in the batch."),
        (ErrorKind.Conflict, "track_batch_conflict" or "track_point_conflict" or "track_upload_already_completed" or "track_incomplete" or "track_concurrency_conflict") => new(409, error.Code, "Tracking operation conflict", "Reconcile the operation with your current upload state."),
        (ErrorKind.NotFound, "activity_not_found") => new(404,error.Code,"Activity not found","The requested activity is unavailable."),
        (ErrorKind.Conflict, "active_activity_exists" or "activity_identifier_conflict" or "invalid_activity_state" or "activity_already_finished" or "idempotency_conflict" or "activity_sequence_gap" or "activity_sequence_conflict" or "activity_concurrency_conflict") => new(409,error.Code,"Activity operation conflict","Reconcile the operation with your current activity state."),
        (ErrorKind.NotFound, "athlete_not_found") => new(404, error.Code, "Athlete profile not found", "Create your athlete profile first."),
        (ErrorKind.Conflict, "athlete_already_exists") => new(409, error.Code, "Athlete profile already exists", "This identity already has an athlete profile."),
        (ErrorKind.Conflict, "username_already_taken") => new(409, error.Code, "Username already taken", "Choose another username."),
        (ErrorKind.Validation, "validation_error") => new(422, error.Code, "Validation failed", "Correct the indicated fields."),
        (ErrorKind.Validation, "invalid_request") => Status(400),
        (ErrorKind.PreconditionRequired, "precondition_required") => new(428, error.Code, "Profile revision required", "Supply the current profile revision."),
        (ErrorKind.PreconditionFailed, "athlete_concurrency_conflict") => new(412, error.Code, "Athlete profile changed", "Read the current profile before updating."),
        (ErrorKind.Validation, "validation_failed") => new(400, "validation_failed", "Validation failed", "Correct the indicated fields."),
        (ErrorKind.NotFound, "resource_not_found") => new(404, "resource_not_found", "Resource not found", "The requested resource does not exist."),
        (ErrorKind.Conflict, "identity_registration_required") => new(409, error.Code, "Identity registration required", "Register your PACE identity first."),
        (ErrorKind.Conflict, "conflict" or "concurrency_conflict") => new(409, error.Code, "Operation conflicts with current state", "Retry after reviewing the current state."),
        (ErrorKind.Forbidden, "identity_disabled") => new(403, error.Code, "Account disabled", "This account is disabled."),
        (ErrorKind.Forbidden, "access_denied") => Status(403),
        (ErrorKind.RuleViolation, "business_rule_violated") => new(422, error.Code, "Business rule violated", "The operation violates a business rule."),
        (ErrorKind.Unavailable, "service_unavailable") => Status(503),
        _ => Status(500)
    };
    public static ProblemDetails Problem(ErrorDescriptor error, HttpContext context) => new()
    {
        Status = error.Status,
        Type = $"urn:pace:problem:{error.Code}",
        Title = error.Title,
        Detail = error.Detail,
        Instance = context.Request.Path,
        Extensions = { ["traceId"] = context.TraceIdentifier, ["errorCode"] = error.Code }
    };
}
