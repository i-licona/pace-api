using FluentValidation;
namespace Pace.Application.Tracking.GetActivityTrack;
public sealed class GetActivityTrackValidator : AbstractValidator<GetActivityTrackQuery>
{
    public GetActivityTrackValidator()
    {
        RuleFor(x => x.Limit).Must(x => x is null or >= 1 and <= 500).WithMessage("Use a page size from one through five hundred.").WithErrorCode("invalid_limit").OverridePropertyName("limit");
        RuleFor(x => x.InvalidFields).Must(x => x is null || x.Count == 0).WithMessage("Provide a valid integer page size.").WithErrorCode("invalid_limit").OverridePropertyName("limit");
    }
}
