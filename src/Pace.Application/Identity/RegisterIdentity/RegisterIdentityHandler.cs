using FluentValidation;
using Pace.Application.Common;
namespace Pace.Application.Identity.RegisterIdentity;

public sealed class RegisterIdentityHandler(ICurrentActor actor, IIdentityStore store, IValidator<RegisterIdentityCommand> validator)
{
    public async Task<Result<IdentityDto>> HandleAsync(RegisterIdentityCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid) return Result<IdentityDto>.Failure(new(ErrorKind.Validation, "validation_failed",
            validation.Errors.Select(x => new ValidationFailure(x.PropertyName, x.ErrorCode, x.ErrorMessage)).ToArray()));
        return await store.RegisterOrGetAsync(actor.Issuer, actor.Subject, command.DisplayName!, cancellationToken);
    }
}
