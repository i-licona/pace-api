using System.Net.Http.Headers;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Api;

public sealed class AuthenticationProblemTests
{
    [Theory]
    [InlineData("missing")]
    [InlineData("malformed")]
    [InlineData("expired")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("signature")]
    [InlineData("future")]
    [InlineData("id")]
    [InlineData("client")]
    [InlineData("subject")]
    [InlineData("oversized_subject")]
    public async Task Rejects_invalid_credentials_with_challenge(string scenario)
    {
        using var factory = new PaceApiFactory(); using var client = factory.CreateClient();
        using var other = new OidcDiscoveryFixture();
        string? token = scenario switch
        {
            "missing" => null,
            "malformed" => "not-a-jwt",
            "expired" => factory.Oidc.Token(expired: true),
            "issuer" => factory.Oidc.Token(issuer: "https://wrong.test"),
            "audience" => factory.Oidc.Token(audience: "wrong"),
            "signature" => other.Token(),
            "future" => factory.Oidc.Token(future: true),
            "id" => factory.Oidc.Token(type: "ID"),
            "oversized_subject" => factory.Oidc.Token(subject: new string('s', 256)),
            "client" => factory.Oidc.Token(client: "service-account"),
            "subject" => factory.Oidc.Token(subject: ""),
            _ => null
        };
        if (token is not null) client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        using var response = await client.GetAsync("/api/v1/identity/me", TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(response, 401, "authentication_required");
        Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
    }
    [Fact]
    public async Task Valid_token_without_scope_is_403_not_401()
    {
        using var factory = new PaceApiFactory(); using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.Oidc.Token(scope: null));
        using var response = await client.GetAsync("/api/v1/identity/me", TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(response, 403, "access_denied");
        Assert.Contains("insufficient_scope", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Discovery_supports_rotated_keys_and_cached_trust_during_outage()
    {
        using var factory = new PaceApiFactory(); using var client = factory.CreateClient();
        var old = factory.Oidc.Token(); factory.Oidc.Rotate(); var current = factory.Oidc.Token();
        foreach (var token in new[] { old, current })
        {
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
            using var response = await client.GetAsync("/__test/protected", TestContext.Current.CancellationToken);
            Assert.Equal(204, (int)response.StatusCode);
        }
        factory.Oidc.Unavailable = true;
        using var cached = await client.GetAsync("/__test/protected", TestContext.Current.CancellationToken); Assert.Equal(204, (int)cached.StatusCode);
        using var unknown = new OidcDiscoveryFixture(); client.DefaultRequestHeaders.Authorization = new("Bearer", unknown.Token());
        using var rejected = await client.GetAsync("/__test/protected", TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(rejected, 401, "authentication_required");
    }
}
