using Pace.Application.Common;
namespace Pace.Application.Identity.GetCurrentIdentity;

public sealed class GetCurrentIdentityHandler(ICurrentActor actor, IIdentityStore store)
{
    public Task<Result<IdentityDto>> HandleAsync(GetCurrentIdentityQuery query, CancellationToken cancellationToken) => store.FindAsync(actor.Issuer, actor.Subject, cancellationToken);
}
