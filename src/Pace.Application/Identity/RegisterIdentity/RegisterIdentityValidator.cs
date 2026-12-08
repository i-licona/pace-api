using FluentValidation;
using System.Text;
using Pace.Domain.Identity;
namespace Pace.Application.Identity.RegisterIdentity;

public sealed class RegisterIdentityValidator : AbstractValidator<RegisterIdentityCommand>
{
    public RegisterIdentityValidator()
    {
        RuleFor(x => x.DisplayName).Must(value => value is not null && value.Trim().EnumerateRunes().Count() is >= 1 and <= 100)
            .WithErrorCode("display_name_length").WithMessage("Display name must contain 1 to 100 characters.")
            .OverridePropertyName("displayName");
        RuleFor(x => x.DisplayName).Must(value => value is null || !value.Any(char.IsControl))
            .WithErrorCode("display_name_characters").WithMessage("Display name must not contain control characters.")
            .OverridePropertyName("displayName");
    }
}
