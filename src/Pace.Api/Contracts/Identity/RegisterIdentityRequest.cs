using System.Text.Json.Serialization;
namespace Pace.Api.Contracts.Identity;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RegisterIdentityRequest(string? DisplayName);
