using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class AthleteAuthorizationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Self_policy_uses_real_bearer_and_local_eligibility_without_identity_scopes()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new PaceApiFactory(postgres.ConnectionString);
        var active = await AthleteTestData.RegisterAsync(factory, true, ct);
        var inactive = await AthleteTestData.RegisterAsync(factory, false, ct);
        using var client = active.Client(factory);
        using var ok = await client.GetAsync("/__test/athletes/self", ct); Assert.Equal(200, (int)ok.StatusCode);
        using var identity = await client.GetAsync("/api/v1/identity/me", ct); Assert.Equal(403, (int)identity.StatusCode);
        using var disabled = inactive.Client(factory);
        using var forbidden = await disabled.GetAsync("/__test/athletes/self", ct);
        await ProblemContractAssertions.AssertProblem(forbidden, 403, "identity_disabled");
        using var unknown = new AthleteTestData(Guid.NewGuid().ToString("N"), Guid.Empty).Client(factory);
        using var missing = await unknown.GetAsync("/__test/athletes/self", ct);
        await ProblemContractAssertions.AssertProblem(missing, 409, "identity_registration_required");
        using var anonymous = factory.CreateClient();
        using var challenge = await anonymous.GetAsync("/__test/athletes/self", ct);
        await ProblemContractAssertions.AssertProblem(challenge, 401, "authentication_required");
        Assert.Contains("Bearer", challenge.Headers.WwwAuthenticate.ToString());
    }
    [Fact]
    public async Task All_real_operations_enforce_local_eligibility_and_preserve_challenges()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var inactive=await AthleteTestData.RegisterAsync(factory,false,ct);
        foreach(var method in new[]{HttpMethod.Post,HttpMethod.Get,HttpMethod.Patch})
        {
            var path=method==HttpMethod.Post?"/api/v1/athletes":"/api/v1/athletes/me";
            foreach(var mode in new[]{"missing","invalid","inactive","unregistered"})
            {
                using var client=factory.CreateClient();
                if(mode=="invalid")client.DefaultRequestHeaders.Authorization=new("Bearer","invalid-token");
                if(mode=="inactive")client.DefaultRequestHeaders.Authorization=new("Bearer",factory.Oidc.Token(inactive.Subject,scope:""));
                if(mode=="unregistered")client.DefaultRequestHeaders.Authorization=new("Bearer",factory.Oidc.Token(Guid.NewGuid().ToString("N"),scope:""));
                using var request=new HttpRequestMessage(method,path);
                if(method!=HttpMethod.Get)request.Content=System.Net.Http.Json.JsonContent.Create(new{username="runner",displayName="Runner"});
                using var response=await client.SendAsync(request,ct);
                var status=mode=="inactive"?403:mode=="unregistered"?409:401;
                await ProblemContractAssertions.AssertProblem(response,status,mode=="inactive"?"identity_disabled":mode=="unregistered"?"identity_registration_required":"authentication_required");
                if(status==401)Assert.Contains("Bearer",response.Headers.WwwAuthenticate.ToString());
            }
        }
    }

}
