using Pace.Application.Common;
using Pace.Domain.Athletes;
namespace Pace.Application.Athletes;

public interface IAthleteRepository
{
    Task<Result<Athlete?>> FindByOwnerAsync(Guid owner, CancellationToken ct);
    Task<Result<bool>> IsUsernameTakenAsync(string canonicalUsername, Guid? excludingId, CancellationToken ct);
    Task<Result<Athlete>> SaveChangesAsync(Athlete candidate, Guid originalVersion, bool changed, CancellationToken ct);
    Task<Result<Athlete>> CreateAsync(Athlete athlete, CancellationToken ct);
}
