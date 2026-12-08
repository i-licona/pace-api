using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Application.Identity;
using Pace.Infrastructure.Persistence;

namespace Pace.IntegrationTests.Infrastructure;

public sealed record AthleteTestData(string Subject, Guid IdentityId)
{
    public static async Task<AthleteTestData> RegisterAsync(PaceApiFactory factory, bool active, CancellationToken ct)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        await db.Database.MigrateAsync(ct);
        var subject = Guid.NewGuid().ToString("N");
        var result = await scope.ServiceProvider.GetRequiredService<IIdentityStore>()
            .RegisterOrGetAsync(OidcDiscoveryFixture.Issuer, subject, "Identity name", ct);
        Assert.True(result.IsSuccess);
        if (!active) await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE identity.users SET is_active = false WHERE id = {result.Value.Id}", ct);
        return new(subject, result.Value.Id);
    }
    public HttpClient Client(PaceApiFactory factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Oidc.Token(Subject, scope: ""));
        return client;
    }
}
