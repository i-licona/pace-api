using System.Net.Http.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class AthleteFailurePrecedenceTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Authentication_binding_eligibility_profile_fields_revision_have_documented_precedence()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var active=await AthleteTestData.RegisterAsync(factory,true,ct);var inactive=await AthleteTestData.RegisterAsync(factory,false,ct);
        using var anonymous=factory.CreateClient();using var denied=await UpdateAthleteEndpointTests.Patch(anonymous,"{",null);await ProblemContractAssertions.AssertProblem(denied,401,"authentication_required");
        using var disabled=inactive.Client(factory);using var bound=await UpdateAthleteEndpointTests.Patch(disabled,"{",null);await ProblemContractAssertions.AssertProblem(bound,400,"invalid_request");
        using var eligible=await UpdateAthleteEndpointTests.Patch(disabled,"{}",null);await ProblemContractAssertions.AssertProblem(eligible,403,"identity_disabled");
        using var client=active.Client(factory);using var absent=await UpdateAthleteEndpointTests.Patch(client,"{}",null);await ProblemContractAssertions.AssertProblem(absent,404,"athlete_not_found");
        using var created=await client.PostAsJsonAsync("/api/v1/athletes",new{username="a"+Guid.NewGuid().ToString("N")[..20],displayName="Runner"},ct);Assert.Equal(201,(int)created.StatusCode);
        using var invalid=await UpdateAthleteEndpointTests.Patch(client,"{}",null);await ProblemContractAssertions.AssertProblem(invalid,422,"validation_error");
        using var revision=await UpdateAthleteEndpointTests.Patch(client,"{\"displayName\":\"Changed\"}",null);await ProblemContractAssertions.AssertProblem(revision,428,"precondition_required");
    }
}
