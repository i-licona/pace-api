using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Tracking;

[Collection(PostgresCollection.Name)]
public sealed class TrackingAuthorizationTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("batch")]
    [InlineData("status")]
    [InlineData("complete")]
    [InlineData("points")]
    public async Task Every_operation_requires_current_admission_and_hides_foreign_receipts(string operation)
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var data = await TrackingTestData.CreateProcessingAsync(factory, ct); using var owner = data.Client(factory);
        var prefix = $"/api/v1/activities/{data.Activity.Start.ActivityId}";
        var batch = new { batchId = Guid.NewGuid(), points = new[] { data.Point(1) } };
        using var accepted = await owner.PostAsJsonAsync(prefix + "/track-points/batches", batch, ct); Assert.Equal(200, (int)accepted.StatusCode);
        Task<HttpResponseMessage> Send(HttpClient client) => operation switch
        {
            "batch" => client.PostAsJsonAsync(prefix + "/track-points/batches", batch, ct),
            "complete" => client.PostAsJsonAsync(prefix + "/track/complete", new { completionOperationId = Guid.NewGuid(), expectedPointCount = 1, lastSequenceNumber = 1 }, ct),
            "points" => client.GetAsync(prefix + "/track-points", ct),
            _ => client.GetAsync(prefix + "/track/sync-status", ct)
        };
        using var anonymous = factory.CreateClient(); using var denied = await Send(anonymous);
        await ProblemContractAssertions.AssertProblem(denied, 401, "authentication_required"); Assert.True(denied.Headers.Contains("WWW-Authenticate"));
        var other = await ActivityTestData.RegisterAsync(factory, ct); using var foreign = other.Client(factory); using var hidden = await Send(foreign);
        await ProblemContractAssertions.AssertProblem(hidden, 404, "activity_not_found");
        Assert.DoesNotContain("19.4326077", await hidden.Content.ReadAsStringAsync(ct));
        using var unregistered = factory.CreateClient(); unregistered.DefaultRequestHeaders.Authorization = new("Bearer", factory.Oidc.Token(Guid.NewGuid().ToString("N"), scope: ""));
        using var registration = await Send(unregistered); await ProblemContractAssertions.AssertProblem(registration, 409, "identity_registration_required");
        var noProfile = await AthleteTestData.RegisterAsync(factory, true, ct); using var profileless = noProfile.Client(factory);
        using var missingProfile = await Send(profileless); await ProblemContractAssertions.AssertProblem(missingProfile, 404, "athlete_not_found");
        await using var scope = factory.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE identity.users SET is_active=false WHERE id={data.Owner.Identity.IdentityId}", ct);
        using var disabled = await Send(owner); await ProblemContractAssertions.AssertProblem(disabled, 403, "identity_disabled");
        Assert.Equal(data.Activity.Persisted, await data.CaptureActivityAsync(factory));
    }
}
