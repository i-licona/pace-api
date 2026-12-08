using Pace.Application.Common;
namespace Pace.Application.Activities;

public static class ActivityErrors
{
    public static readonly ApplicationError NotFound=new(ErrorKind.NotFound,"activity_not_found");
    public static readonly ApplicationError ActiveExists=new(ErrorKind.Conflict,"active_activity_exists");
    public static readonly ApplicationError IdentifierConflict=new(ErrorKind.Conflict,"activity_identifier_conflict");
    public static readonly ApplicationError InvalidState=new(ErrorKind.Conflict,"invalid_activity_state");
    public static readonly ApplicationError AlreadyFinished=new(ErrorKind.Conflict,"activity_already_finished");
    public static readonly ApplicationError IdempotencyConflict=new(ErrorKind.Conflict,"idempotency_conflict");
    public static readonly ApplicationError SequenceGap=new(ErrorKind.Conflict,"activity_sequence_gap");
    public static readonly ApplicationError SequenceConflict=new(ErrorKind.Conflict,"activity_sequence_conflict");
    public static readonly ApplicationError ConcurrencyConflict=new(ErrorKind.Conflict,"activity_concurrency_conflict");
    public static readonly ApplicationError Unavailable=new(ErrorKind.Unavailable,"service_unavailable");
    public static ApplicationError Validation(string field,string code,string message)=>new(ErrorKind.Validation,"validation_error",[new(field,code,message)]);
}
