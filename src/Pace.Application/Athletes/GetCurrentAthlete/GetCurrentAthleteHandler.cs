using Pace.Application.Common;
using Pace.Application.Identity;
namespace Pace.Application.Athletes.GetCurrentAthlete;

public sealed class GetCurrentAthleteHandler(ICurrentIdentityResolver resolver, IAthleteRepository repository)
{
    public async Task<Result<AthleteDto>> HandleAsync(GetCurrentAthleteQuery query, CancellationToken ct)
    {
        var owner = await resolver.ResolveAsync(ct);
        if (!owner.IsSuccess) return Result<AthleteDto>.Failure(owner.Error!);
        var found = await repository.FindByOwnerAsync(owner.Value, ct);
        return !found.IsSuccess ? Result<AthleteDto>.Failure(found.Error!) : found.Value is null
            ? Result<AthleteDto>.Failure(AthleteErrors.NotFound) : Result<AthleteDto>.Success(AthleteDto.From(found.Value));
    }
}
