using System.Net.Http.Json;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class GetCurrentAthleteEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Reads_own_profile_across_fresh_host_without_mutation_or_implicit_creation()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await AthleteTestData.RegisterAsync(factory,true,ct);using var client=owner.Client(factory);
        using var absent=await client.GetAsync("/api/v1/athletes/me",ct);await ProblemContractAssertions.AssertProblem(absent,404,"athlete_not_found");
        using var created=await client.PostAsJsonAsync("/api/v1/athletes",new{username="a"+Guid.NewGuid().ToString("N")[..20],displayName="Athlete name",heightCm=180.25m,weightKg=75.50m,preferredDistanceUnit="Miles"},ct);
        Assert.Equal(201,(int)created.StatusCode);var original=await created.Content.ReadFromJsonAsync<JsonElement>(ct);
        using var fresh=new PaceApiFactory(postgres.ConnectionString);using var reader=owner.Client(fresh);
        for(var i=0;i<2;i++)
        {
            using var read=await reader.GetAsync("/api/v1/athletes/me",ct);Assert.Equal(200,(int)read.StatusCode);
            Assert.Equal(created.Headers.ETag,read.Headers.ETag);Assert.True(read.Headers.CacheControl?.NoStore);
            Assert.Equal(original.GetRawText(),(await read.Content.ReadFromJsonAsync<JsonElement>(ct)).GetRawText());
        }
        var other=await AthleteTestData.RegisterAsync(fresh,true,ct);using var outsider=other.Client(fresh);
        using var otherRead=await outsider.GetAsync("/api/v1/athletes/me",ct);await ProblemContractAssertions.AssertProblem(otherRead,404,"athlete_not_found");
    }
}
