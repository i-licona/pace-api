using FluentValidation;
using Pace.Application.Common;
using Pace.Application.Identity;
using Pace.Domain.Athletes;
namespace Pace.Application.Athletes.UpdateAthlete;

public sealed class UpdateAthleteHandler(ICurrentIdentityResolver resolver, IAthleteRepository repository,
    IValidator<UpdateAthleteCommand> validator, TimeProvider clock)
{
    public async Task<Result<AthleteDto>> HandleAsync(UpdateAthleteCommand command, CancellationToken ct)
    {
        var owner = await resolver.ResolveAsync(ct);
        if (!owner.IsSuccess) return Result<AthleteDto>.Failure(owner.Error!);
        var found = await repository.FindByOwnerAsync(owner.Value, ct);
        if (!found.IsSuccess) return Result<AthleteDto>.Failure(found.Error!);
        if (found.Value is not { } athlete) return Result<AthleteDto>.Failure(AthleteErrors.NotFound);
        var validation = await validator.ValidateAsync(command, ct);
        if (!validation.IsValid) return Result<AthleteDto>.Failure(new(ErrorKind.Validation,"validation_error",
            validation.Errors.Select(e => new ValidationFailure(e.PropertyName,e.ErrorCode,e.ErrorMessage)).ToArray()));
        var error = command.Revision.State switch
        {
            RevisionState.Missing => AthleteErrors.RevisionRequired,
            RevisionState.Invalid => AthleteErrors.InvalidRequest,
            RevisionState.NonMatching => AthleteErrors.ConcurrencyConflict,
            RevisionState.Exact when command.Revision.ExpectedVersion != athlete.Version => AthleteErrors.ConcurrencyConflict,
            RevisionState.Exact => null,
            _ => AthleteErrors.InvalidRequest
        };
        if (error is not null) return Result<AthleteDto>.Failure(error);
        var username = command.Username.IsSpecified ? new Username(command.Username.Value!) : athlete.Username;
        if (username != athlete.Username)
        {
            var taken = await repository.IsUsernameTakenAsync(username.Value, athlete.Id, ct);
            if (!taken.IsSuccess) return Result<AthleteDto>.Failure(taken.Error!);
            if (taken.Value) return Result<AthleteDto>.Failure(AthleteErrors.UsernameTaken);
        }
        var original = athlete.Version;
        var changed = athlete.ApplyProfileChanges(username.Value,command.DisplayName.IsSpecified ? command.DisplayName.Value! : athlete.DisplayName.Value,
            command.HeightCm.IsSpecified ? command.HeightCm.Value : athlete.HeightCm,command.WeightKg.IsSpecified ? command.WeightKg.Value : athlete.WeightKg,
            command.PreferredDistanceUnit.IsSpecified ? command.PreferredDistanceUnit.Value == "Miles" ? DistanceUnit.Miles : DistanceUnit.Kilometers : athlete.PreferredDistanceUnit,
            clock.GetUtcNow().UtcDateTime);
        var saved = await repository.SaveChangesAsync(athlete,original,changed,ct);
        return saved.IsSuccess ? Result<AthleteDto>.Success(AthleteDto.From(saved.Value)) : Result<AthleteDto>.Failure(saved.Error!);
    }
}
