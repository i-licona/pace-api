using Pace.Application.Common;
namespace Pace.Application.Identity;

public sealed class CurrentIdentityResolver(ICurrentActor actor, IIdentityStore store) : ICurrentIdentityResolver
{
    public async Task<Result<Guid>> ResolveAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await store.FindAsync(actor.Issuer, actor.Subject, cancellationToken);
        return result.IsSuccess ? Result<Guid>.Success(result.Value.Id) : Result<Guid>.Failure(result.Error!);
    }
}
