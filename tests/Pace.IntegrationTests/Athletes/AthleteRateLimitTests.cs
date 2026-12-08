using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class AthleteRateLimitTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Athlete_policy_limits_partition_by_owner_and_keep_retry_headers_and_health()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await AthleteTestData.RegisterAsync(factory,true,ct);
        using var host=factory.WithWebHostBuilder(b=>b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{{"RateLimiting:AthleteReadPermits","1"},{"RateLimiting:AthleteCreatePermits","1"},{"RateLimiting:AthleteUpdatePermits","1"}})));
        using var client=host.CreateClient();client.DefaultRequestHeaders.Authorization=new("Bearer",factory.Oidc.Token(owner.Subject,scope:""));
        using var created=await client.PostAsJsonAsync("/api/v1/athletes",new{username="a"+Guid.NewGuid().ToString("N")[..20],displayName="Runner"},ct);Assert.Equal(201,(int)created.StatusCode);
        using var createLimit=await client.PostAsJsonAsync("/api/v1/athletes",new{username="another",displayName="Runner"},ct);await ProblemContractAssertions.AssertProblem(createLimit,429,"rate_limit_exceeded");Assert.NotNull(createLimit.Headers.RetryAfter);
        using var first=await client.GetAsync("/api/v1/athletes/me",ct);Assert.Equal(200,(int)first.StatusCode);
        using var limited=await client.GetAsync("/api/v1/athletes/me",ct);await ProblemContractAssertions.AssertProblem(limited,429,"rate_limit_exceeded");Assert.NotNull(limited.Headers.RetryAfter);
        using var patch=await UpdateAthleteEndpointTests.Patch(client,"{\"displayName\":\"Updated\"}",created.Headers.ETag!.ToString());Assert.Equal(200,(int)patch.StatusCode);
        using var patchLimit=await UpdateAthleteEndpointTests.Patch(client,"{\"displayName\":\"Updated\"}",patch.Headers.ETag!.ToString());await ProblemContractAssertions.AssertProblem(patchLimit,429,"rate_limit_exceeded");Assert.NotNull(patchLimit.Headers.RetryAfter);
        using var health=await client.GetAsync("/health/live",ct);Assert.Equal(200,(int)health.StatusCode);
        using var method=await client.DeleteAsync("/api/v1/athletes/me",ct);await ProblemContractAssertions.AssertProblem(method,405,"method_not_allowed");Assert.Contains("GET",method.Content.Headers.Allow);
    }
}
