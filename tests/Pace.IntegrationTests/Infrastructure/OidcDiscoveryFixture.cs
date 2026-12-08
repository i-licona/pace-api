using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class OidcDiscoveryFixture : HttpMessageHandler
{
    public const string Issuer = "https://issuer.test/realms/pace";
    private readonly List<RSA> keys = [];
    private readonly List<JsonWebKey> published = [];
    public RsaSecurityKey Key { get; private set; } = null!;
    public bool Unavailable { get; set; }
    public OidcDiscoveryFixture() => Rotate();
    public void Rotate()
    {
        var rsa = RSA.Create(2048); keys.Add(rsa);
        Key = new RsaSecurityKey(rsa) { KeyId = Guid.NewGuid().ToString() };
        published.Add(JsonWebKeyConverter.ConvertFromRSASecurityKey(Key));
    }
    public string Token(string subject = "athlete", string? scope = "pace.identity.register pace.identity.read", string? issuer = null,
        string audience = "pace-api", bool expired = false, string type = "Bearer", string client = "pace-flutter", bool future = false)
    {
        var claims = new List<Claim> { new("sub", subject), new("typ", type), new("azp", client) };
        if (scope is not null) claims.Add(new("scope", scope));
        var now = DateTime.UtcNow;
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(issuer ?? Issuer, audience, claims,
            expired ? now.AddHours(-2) : future ? now.AddHours(1) : now.AddMinutes(-1),
            expired ? now.AddHours(-1) : now.AddHours(2), new SigningCredentials(Key, SecurityAlgorithms.RsaSha256)));
    }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Unavailable) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        object data = request.RequestUri!.AbsolutePath.EndsWith("openid-configuration", StringComparison.Ordinal)
            ? new { issuer = Issuer, jwks_uri = Issuer + "/keys", authorization_endpoint = Issuer + "/auth", token_endpoint = Issuer + "/token", id_token_signing_alg_values_supported = new[] { "RS256" } }
            : new { keys = published.ToArray() };
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json") });
    }
    protected override void Dispose(bool disposing) { if (disposing) foreach (var key in keys) key.Dispose(); base.Dispose(disposing); }
}
