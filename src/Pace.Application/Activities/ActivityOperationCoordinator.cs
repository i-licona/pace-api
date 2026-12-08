using FluentValidation;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Application.Activities;

public sealed class ActivityOperationCoordinator(ICurrentAthleteResolver resolver,IActivityRepository repository,
    IValidator<ActivityOperationInput> validator,TimeProvider clock)
{
    private static Result<AcceptedActivityOutcome> Fail(ApplicationError error)=>Result<AcceptedActivityOutcome>.Failure(error);
    private static ApplicationError Validation(FluentValidation.Results.ValidationResult result,ActivityOperationType action)=>new(ErrorKind.Validation,"validation_error",
        result.Errors.Select(e=>new ValidationFailure(action==ActivityOperationType.Start&&e.PropertyName=="occurredAtUtc"?"startedAtUtc":e.PropertyName,e.ErrorCode,e.ErrorMessage)).ToArray());
    public async Task<Result<AcceptedActivityOutcome>> ExecuteAsync(ActivityOperationInput input,CancellationToken ct)
    {
        var owner=await resolver.ResolveAsync(ct);
        if(!owner.IsSuccess)return Fail(owner.Error!);
        RunningActivity? activity=null;
        if(input.Action!=ActivityOperationType.Start && input.ActivityId is {} id)
        {
            var found=await repository.FindByOwnerAsync(id,owner.Value.AthleteId,ct);
            if(!found.IsSuccess)return Fail(found.Error!);
            if(found.Value is null)return Fail(ActivityErrors.NotFound);
            activity=found.Value;
        }
        input=input with{ReceivedAtUtc=ActivityTimeRules.NormalizeServer(clock.GetUtcNow())};
        var validation=await validator.ValidateAsync(input,ct);
        if(!validation.IsValid)return Fail(Validation(validation,input.Action));
        var request=new ActivityOperationIdentity(input.ActivityId!.Value,input.Action,input.SequenceNumber!.Value,input.OccurredAtUtc!.Value);
        var accepted=await repository.FindAcceptedAsync(owner.Value.IdentityId,input.OperationId!.Value,ct);
        if(!accepted.IsSuccess)return Fail(accepted.Error!);
        if(accepted.Value is {} prior)return prior.Request==request?Result<AcceptedActivityOutcome>.Success(prior.Outcome(true)):Fail(ActivityErrors.IdempotencyConflict);
        validation=await validator.ValidateAsync(input,o=>o.IncludeRuleSets(input.Action==ActivityOperationType.Start?new[]{"NewEvent","NewStart"}:new[]{"NewEvent"}),ct);
        if(!validation.IsValid)return Fail(Validation(validation,input.Action));
        ActivityChangeSet changes=new(null,false);Guid original=default;
        if(input.Action==ActivityOperationType.Start)
        {
            var exists=await repository.ActivityIdExistsAsync(request.ActivityId,ct);
            if(!exists.IsSuccess)return Fail(exists.Error!);
            if(exists.Value)return Fail(ActivityErrors.IdentifierConflict);
            var active=await repository.HasActiveAsync(owner.Value.AthleteId,ct);
            if(!active.IsSuccess)return Fail(active.Error!);
            if(active.Value)return Fail(ActivityErrors.ActiveExists);
            activity=RunningActivity.Start(request.ActivityId,owner.Value.AthleteId,request.OccurredAtUtc,input.ReceivedAtUtc);
        }
        else
        {
            if(activity is null)return Fail(ActivityErrors.NotFound);
            if(activity.LastSequenceNumber==long.MaxValue||request.SequenceNumber<=activity.LastSequenceNumber)return Fail(ActivityErrors.SequenceConflict);
            if(request.SequenceNumber!=activity.LastSequenceNumber+1)return Fail(ActivityErrors.SequenceGap);
            if(activity.Status is ActivityStatus.Processing or ActivityStatus.Completed)return Fail(ActivityErrors.AlreadyFinished);
            if(!activity.Allows(request.Action))return Fail(ActivityErrors.InvalidState);
            if(request.OccurredAtUtc<activity.LastOccurredAtUtc)return Fail(ActivityErrors.Validation("occurredAtUtc","invalid_chronology","Occurrence must not precede the accepted lifecycle history."));
            original=activity.Version;
            changes=activity.Apply(request.Action,request.SequenceNumber,request.OccurredAtUtc,input.ReceivedAtUtc);
        }
        var operation=new AcceptedActivityOperation(owner.Value.IdentityId,input.OperationId.Value,request,input.ReceivedAtUtc,changes.LongGapDetected,
            ActivitySnapshot.From(activity,request.OccurredAtUtc),activity.Version);
        return input.Action==ActivityOperationType.Start?await repository.SaveNewAsync(activity,operation,ct)
            :await repository.SaveMutationAsync(activity,original,changes,operation,ct);
    }
}
