using Pace.Application.Common;
namespace Pace.Application.Identity;

public interface ICurrentIdentityResolver
{
    Task<Result<Guid>> ResolveAsync(CancellationToken cancellationToken);
}
