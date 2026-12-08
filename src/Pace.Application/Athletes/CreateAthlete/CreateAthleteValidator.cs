using FluentValidation;
using Pace.Domain.Athletes;
namespace Pace.Application.Athletes.CreateAthlete;

public sealed class CreateAthleteValidator : AbstractValidator<CreateAthleteCommand>
{
    public CreateAthleteValidator()
    {
        RuleFor(x => x.Username).Must(Username.IsValid).WithMessage("Provide a valid, available-format username.").WithErrorCode("invalid_username").OverridePropertyName("username");
        RuleFor(x => x.DisplayName).Must(DisplayName.IsValid).WithMessage("Provide a name of 2–60 characters without controls.").WithErrorCode("invalid_display_name").OverridePropertyName("displayName");
        RuleFor(x => x.HeightCm).Must(PhysicalMeasurements.ValidHeight).WithMessage("Use 80–250 cm with at most two decimal places.").WithErrorCode("invalid_height").OverridePropertyName("heightCm");
        RuleFor(x => x.WeightKg).Must(PhysicalMeasurements.ValidWeight).WithMessage("Use 20–350 kg with at most two decimal places.").WithErrorCode("invalid_weight").OverridePropertyName("weightKg");
        RuleFor(x => x.PreferredDistanceUnit).Must(x => !x.IsSpecified || x.Value is "Kilometers" or "Miles")
            .WithMessage("Choose Kilometers or Miles.").WithErrorCode("invalid_distance_unit").OverridePropertyName("preferredDistanceUnit");
    }
}
