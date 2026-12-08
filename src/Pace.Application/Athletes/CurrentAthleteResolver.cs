using Pace.Application.Common;
using Pace.Application.Identity;
namespace Pace.Application.Athletes;

public sealed class CurrentAthleteResolver(ICurrentIdentityResolver identity, IAthleteRepository athletes) : ICurrentAthleteResolver
{
    public async Task<Result<CurrentAthleteIdentity>> ResolveAsync(CancellationToken ct)
    {
        var owner=await identity.ResolveAsync(ct);
        if(!owner.IsSuccess)return Result<CurrentAthleteIdentity>.Failure(owner.Error!);
        var athlete=await athletes.FindByOwnerAsync(owner.Value,ct);
        if(!athlete.IsSuccess)return Result<CurrentAthleteIdentity>.Failure(athlete.Error!);
        return athlete.Value is null ? Result<CurrentAthleteIdentity>.Failure(AthleteErrors.NotFound)
            : Result<CurrentAthleteIdentity>.Success(new(owner.Value,athlete.Value.Id));
    }
}
