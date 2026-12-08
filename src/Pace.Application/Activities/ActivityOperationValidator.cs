using FluentValidation;
using Pace.Domain.Activities;
namespace Pace.Application.Activities;

public sealed class ActivityOperationValidator:AbstractValidator<ActivityOperationInput>
{
    public ActivityOperationValidator()
    {
        RuleFor(x=>x.ActivityId).Must(x=>x.HasValue&&x!=Guid.Empty).WithMessage("Provide a nonempty activity UUID.").WithErrorCode("required_activity_id").OverridePropertyName("activityId");
        RuleFor(x=>x.OperationId).Must(x=>x.HasValue&&x!=Guid.Empty).WithMessage("Provide a nonempty operation UUID.").WithErrorCode("required_operation_id").OverridePropertyName("operationId");
        RuleFor(x=>x.SequenceNumber).Must(x=>x is >0).WithMessage("Provide a positive operation sequence.").WithErrorCode("invalid_sequence").OverridePropertyName("sequenceNumber");
        RuleFor(x=>x.OccurredAtUtc).Must(x=>x.HasValue&&x.Value.Offset==TimeSpan.Zero&&ActivityTimeRules.IsRepresentable(x.Value))
            .WithMessage("Provide an explicit UTC/offset timestamp representable in microseconds.").WithErrorCode("invalid_event_time").OverridePropertyName("occurredAtUtc");
        RuleSet("NewEvent",()=>
        {
            RuleFor(x=>x.OccurredAtUtc).Must((input,time)=>time.HasValue&&ActivityTimeRules.IsAcceptableFuture(time.Value,input.ReceivedAtUtc))
                .WithMessage("Occurrence must not exceed the permitted future tolerance.").WithErrorCode("future_event_time").OverridePropertyName("occurredAtUtc");
        });
        RuleSet("NewStart",()=>
        {
            RuleFor(x=>x.SequenceNumber).Equal(1).WithMessage("A new run starts at sequence one.").WithErrorCode("initial_sequence").OverridePropertyName("sequenceNumber");
        });
    }
}
