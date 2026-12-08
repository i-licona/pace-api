using Pace.Application.Common;
namespace Pace.Application.Athletes;

public sealed record CurrentAthleteIdentity(Guid IdentityId, Guid AthleteId);
public interface ICurrentAthleteResolver
{
    Task<Result<CurrentAthleteIdentity>> ResolveAsync(CancellationToken ct);
}
