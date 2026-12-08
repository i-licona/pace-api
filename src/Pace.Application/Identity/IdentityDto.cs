namespace Pace.Application.Identity;

public sealed record IdentityDto(Guid Id, string DisplayName, DateTimeOffset CreatedAtUtc);
