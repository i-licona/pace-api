using FluentValidation;
using Pace.Application.Common;
using Pace.Application.Identity;
using Pace.Domain.Athletes;
namespace Pace.Application.Athletes.CreateAthlete;

public sealed class CreateAthleteHandler(ICurrentIdentityResolver resolver, IAthleteRepository repository,
    IValidator<CreateAthleteCommand> validator, TimeProvider clock)
{
    public async Task<Result<AthleteDto>> HandleAsync(CreateAthleteCommand command, CancellationToken ct)
    {
        var owner = await resolver.ResolveAsync(ct);
        if (!owner.IsSuccess) return Result<AthleteDto>.Failure(owner.Error!);
        var validation = await validator.ValidateAsync(command, ct);
        if (!validation.IsValid) return Result<AthleteDto>.Failure(new(ErrorKind.Validation, "validation_error",
            validation.Errors.Select(e => new ValidationFailure(e.PropertyName, e.ErrorCode, e.ErrorMessage)).ToArray()));
        var existing = await repository.FindByOwnerAsync(owner.Value, ct);
        if (!existing.IsSuccess) return Result<AthleteDto>.Failure(existing.Error!);
        if (existing.Value is not null) return Result<AthleteDto>.Failure(AthleteErrors.AlreadyExists);
        var username = new Username(command.Username!);
        var taken = await repository.IsUsernameTakenAsync(username.Value, null, ct);
        if (!taken.IsSuccess) return Result<AthleteDto>.Failure(taken.Error!);
        if (taken.Value)
        {
            // A concurrent create may have committed after the first owner lookup.
            var ownerNow = await repository.FindByOwnerAsync(owner.Value, ct);
            if (!ownerNow.IsSuccess) return Result<AthleteDto>.Failure(ownerNow.Error!);
            return Result<AthleteDto>.Failure(ownerNow.Value is not null ? AthleteErrors.AlreadyExists : AthleteErrors.UsernameTaken);
        }
        var unit = command.PreferredDistanceUnit.IsSpecified && command.PreferredDistanceUnit.Value == "Miles" ? DistanceUnit.Miles : DistanceUnit.Kilometers;
        var athlete = Athlete.CreateProfile(owner.Value, username.Value, command.DisplayName!, command.HeightCm, command.WeightKg, unit, clock.GetUtcNow().UtcDateTime);
        var saved = await repository.CreateAsync(athlete, ct);
        return saved.IsSuccess ? Result<AthleteDto>.Success(AthleteDto.From(saved.Value)) : Result<AthleteDto>.Failure(saved.Error!);
    }
}
