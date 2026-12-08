using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Identity;

[Collection(PostgresCollection.Name)]
public sealed class IdentityEndpointsTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Concurrent_registration_is_atomic_and_read_is_side_effect_free()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        await db.Database.MigrateAsync(ct);
        var initialUserCount = await db.Users.CountAsync(ct);
        var subject = Guid.NewGuid().ToString(); using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Oidc.Token(subject));
        using var missing = await client.GetAsync("/api/v1/identity/me", ct);
        await ProblemContractAssertions.AssertProblem(missing, 409, "identity_registration_required");
        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => client.PostAsJsonAsync("/api/v1/identity/registrations", new { displayName = "Runner" }, ct)));
        var ids = new List<Guid>();
        foreach (var response in responses)
        {
            using (response) { Assert.Equal(200, (int)response.StatusCode); using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct)); ids.Add(body.RootElement.GetProperty("id").GetGuid()); }
        }
        var id = Assert.Single(ids.Distinct());
        Assert.Equal(1, await db.ExternalIdentities.CountAsync(x => x.Subject == subject, ct));
        Assert.Equal(1, await db.Users.CountAsync(x => x.Id == id, ct));
        Assert.Equal(initialUserCount + 1, await db.Users.CountAsync(ct));
        using var repeat = await client.PostAsJsonAsync("/api/v1/identity/registrations", new { displayName = "Other name" }, ct);
        using var repeatBody = JsonDocument.Parse(await repeat.Content.ReadAsStringAsync(ct));
        Assert.Equal("Runner", repeatBody.RootElement.GetProperty("displayName").GetString());
        using var me = await client.GetAsync("/api/v1/identity/me", ct); Assert.Equal(200, (int)me.StatusCode);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE identity.users SET is_active=false WHERE id={id}", ct);
        using var disabled = await client.GetAsync("/api/v1/identity/me", ct);
        await ProblemContractAssertions.AssertProblem(disabled, 403, "identity_disabled");
        using var denied = await client.PostAsJsonAsync("/api/v1/identity/registrations", new { displayName = "Valid" }, ct);
        await ProblemContractAssertions.AssertProblem(denied, 403, "identity_disabled");
    }
}
