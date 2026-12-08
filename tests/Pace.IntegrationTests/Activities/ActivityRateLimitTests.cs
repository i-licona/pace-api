using System.Net.Http.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityRateLimitTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Mutation_and_read_budgets_preserve_retry_headers_without_reserving_rejected_operations()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString,settings:new Dictionary<string,string?>{{"RateLimiting:ActivityMutationPermits","1"},{"RateLimiting:ActivityReadPermits","1"}});
        var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);var run=await ActivityLifecycleEndpointTests.Start(factory,client,owner);
        var operation=Guid.NewGuid();using var limited=await ActivityLifecycleEndpointTests.Change(client,run.Id,"pause",2,run.Start.AddMinutes(1),operation);await ProblemContractAssertions.AssertProblem(limited,429,"rate_limit_exceeded");Assert.NotNull(limited.Headers.RetryAfter);
        using var first=await client.GetAsync($"/api/v1/activities/{run.Id}",ct);Assert.Equal(200,(int)first.StatusCode);
        using var readLimit=await client.GetAsync("/api/v1/activities",ct);await ProblemContractAssertions.AssertProblem(readLimit,429,"rate_limit_exceeded");Assert.NotNull(readLimit.Headers.RetryAfter);
        using var health=await client.GetAsync("/health/live",ct);Assert.Equal(200,(int)health.StatusCode);
        using var method=await client.DeleteAsync($"/api/v1/activities/{run.Id}",ct);await ProblemContractAssertions.AssertProblem(method,405,"method_not_allowed");Assert.Contains("GET",method.Content.Headers.Allow);
        using var fresh=new PaceApiFactory(postgres.ConnectionString);using var retry=owner.Client(fresh);
        using var accepted=await ActivityLifecycleEndpointTests.Change(retry,run.Id,"pause",2,run.Start.AddMinutes(1),operation);Assert.Equal(200,(int)accepted.StatusCode);Assert.Equal("false",Assert.Single(accepted.Headers.GetValues("Idempotency-Replayed")));
    }
}
public sealed class ActivityRateConfigurationTests
{
    [Theory][InlineData("ActivityMutationPermits",0)][InlineData("ActivityMutationPermits",-1)][InlineData("ActivityReadPermits",0)][InlineData("ActivityReadPermits",-1)]
    public void Nonpositive_limits_are_rejected(string key,int value)
    {
        using var factory=new PaceApiFactory(settings:new Dictionary<string,string?>{{"RateLimiting:"+key,value.ToString(System.Globalization.CultureInfo.InvariantCulture)}});
        Assert.Throws<InvalidOperationException>(()=>factory.CreateClient());
    }
}
