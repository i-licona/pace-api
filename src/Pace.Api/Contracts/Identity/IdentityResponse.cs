using Pace.Application.Identity;
namespace Pace.Api.Contracts.Identity;

public sealed record IdentityResponse(Guid Id, string DisplayName, DateTimeOffset CreatedAtUtc)
{
    public static IdentityResponse From(IdentityDto identity) => new(identity.Id, identity.DisplayName, identity.CreatedAtUtc);
}
