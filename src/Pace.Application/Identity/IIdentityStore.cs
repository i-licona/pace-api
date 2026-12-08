using Pace.Application.Common;
namespace Pace.Application.Identity;

public interface IIdentityStore
{
    Task<Result<IdentityDto>> RegisterOrGetAsync(string issuer, string subject, string displayName, CancellationToken cancellationToken);
    Task<Result<IdentityDto>> FindAsync(string issuer, string subject, CancellationToken cancellationToken);
}
