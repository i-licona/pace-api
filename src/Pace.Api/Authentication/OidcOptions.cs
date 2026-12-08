namespace Pace.Api.Authentication;

public sealed class OidcOptions
{
    public string Authority { get; set; } = "";
    public string Audience { get; set; } = "";
    public bool RequireHttpsMetadata { get; set; } = true;
    public string[] AllowedAlgorithms { get; set; } = ["RS256"];
    public string[] AllowedClientIds { get; set; } = [];
    public int ClockSkewSeconds { get; set; } = 60;
    public string AccessTokenProfile { get; set; } = "KeycloakBearer";
    public string ClientIdClaim { get; set; } = "azp";
    public string RegisterScope { get; set; } = "pace.identity.register";
    public string ReadScope { get; set; } = "pace.identity.read";
    public static bool Valid(OidcOptions o, bool production) => Uri.TryCreate(o.Authority, UriKind.Absolute, out var uri)
        && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment)
        && (uri.Scheme == "https" || (!production && uri.Scheme == "http"))
        && (!production || o.RequireHttpsMetadata) && !string.IsNullOrWhiteSpace(o.Audience)
        && o.AllowedAlgorithms.Length > 0 && o.AllowedAlgorithms.All(x => x == "RS256")
        && o.AllowedClientIds.Length > 0 && o.AllowedClientIds.All(x => !string.IsNullOrWhiteSpace(x))
        && o.ClockSkewSeconds is >= 0 and <= 120 && o.AccessTokenProfile == "KeycloakBearer"
        && o.ClientIdClaim is "azp" or "client_id"
        && !string.IsNullOrWhiteSpace(o.RegisterScope) && !string.IsNullOrWhiteSpace(o.ReadScope) && o.RegisterScope != o.ReadScope
        && new[] { o.RegisterScope, o.ReadScope }.All(s => s.All(c => c is >= '!' and <= '~' && c is not '"' and not '\\'));
}
