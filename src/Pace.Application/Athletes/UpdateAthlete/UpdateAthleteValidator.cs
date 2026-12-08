using FluentValidation;
using Pace.Domain.Athletes;
namespace Pace.Application.Athletes.UpdateAthlete;

public sealed class UpdateAthleteValidator : AbstractValidator<UpdateAthleteCommand>
{
    public UpdateAthleteValidator()
    {
        RuleFor(x => x).Must(x => x.Username.IsSpecified || x.DisplayName.IsSpecified || x.HeightCm.IsSpecified || x.WeightKg.IsSpecified || x.PreferredDistanceUnit.IsSpecified)
            .WithMessage("Specify at least one profile field.").WithErrorCode("empty_patch").OverridePropertyName("profile");
        RuleFor(x => x.Username).Must(x => !x.IsSpecified || Username.IsValid(x.Value)).WithMessage("Provide a valid username.").WithErrorCode("invalid_username").OverridePropertyName("username");
        RuleFor(x => x.DisplayName).Must(x => !x.IsSpecified || DisplayName.IsValid(x.Value)).WithMessage("Provide a name of 2–60 characters without controls.").WithErrorCode("invalid_display_name").OverridePropertyName("displayName");
        RuleFor(x => x.HeightCm).Must(x => !x.IsSpecified || PhysicalMeasurements.ValidHeight(x.Value)).WithMessage("Use 80–250 cm with at most two decimal places.").WithErrorCode("invalid_height").OverridePropertyName("heightCm");
        RuleFor(x => x.WeightKg).Must(x => !x.IsSpecified || PhysicalMeasurements.ValidWeight(x.Value)).WithMessage("Use 20–350 kg with at most two decimal places.").WithErrorCode("invalid_weight").OverridePropertyName("weightKg");
        RuleFor(x => x.PreferredDistanceUnit).Must(x => !x.IsSpecified || x.Value is "Kilometers" or "Miles").WithMessage("Choose Kilometers or Miles.").WithErrorCode("invalid_distance_unit").OverridePropertyName("preferredDistanceUnit");
    }
}
