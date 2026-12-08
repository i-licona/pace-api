using System.Net.Http.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

[Collection(PostgresCollection.Name)]
public sealed class ActivityAuthorizationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task All_seven_operations_enforce_current_eligibility_and_foreign_identifier_privacy()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await ActivityTestData.RegisterAsync(factory,ct);using var client=owner.Client(factory);var run=await ActivityLifecycleEndpointTests.Start(factory,client,owner);
        var inactive=await AthleteTestData.RegisterAsync(factory,false,ct);var missing=await AthleteTestData.RegisterAsync(factory,true,ct);
        var foreign=await ActivityTestData.RegisterAsync(factory,ct);
        var routes=new[]{("POST","/api/v1/activities"),("POST",$"/api/v1/activities/{run.Id}/pause"),("POST",$"/api/v1/activities/{run.Id}/resume"),("POST",$"/api/v1/activities/{run.Id}/finish"),("POST",$"/api/v1/activities/{run.Id}/discard"),("GET",$"/api/v1/activities/{run.Id}"),("GET","/api/v1/activities")};
        foreach(var (method,path) in routes)
        foreach(var mode in new[]{"anonymous","invalid","expired","inactive","unregistered","profile"})
        {
            using var caller=factory.CreateClient();
            if(mode!="anonymous")caller.DefaultRequestHeaders.Authorization=new("Bearer",mode switch
            {
                "invalid"=>"invalid-token","expired"=>factory.Oidc.Token("expired",scope:"",expired:true),"inactive"=>factory.Oidc.Token(inactive.Subject,scope:""),"profile"=>factory.Oidc.Token(missing.Subject,scope:""),_=>factory.Oidc.Token(Guid.NewGuid().ToString("N"),scope:"")
            });
            using var request=new HttpRequestMessage(new HttpMethod(method),path);
            if(method=="POST")request.Content=path.EndsWith("/activities",StringComparison.Ordinal)?JsonContent.Create(new{activityId=Guid.NewGuid(),operationId=Guid.NewGuid(),sequenceNumber=1,startedAtUtc=run.Start}):JsonContent.Create(new{operationId=Guid.NewGuid(),sequenceNumber=2,occurredAtUtc=run.Start.AddMinutes(1)});
            using var response=await caller.SendAsync(request,ct);var status=mode=="inactive"?403:mode=="unregistered"?409:mode=="profile"?404:401;
            await ProblemContractAssertions.AssertProblem(response,status,mode=="inactive"?"identity_disabled":mode=="unregistered"?"identity_registration_required":mode=="profile"?"athlete_not_found":"authentication_required");
            if(status==401)Assert.Contains("Bearer",response.Headers.WwwAuthenticate.ToString());
        }
        using var outsider=foreign.Client(factory);
        foreach(var action in new[]{"pause","resume","finish","discard"})
        {
            using var denied=await ActivityLifecycleEndpointTests.Change(outsider,run.Id,action,2,run.Start.AddMinutes(1));await ProblemContractAssertions.AssertProblem(denied,404,"activity_not_found");
        }
        using var hidden=await outsider.GetAsync($"/api/v1/activities/{run.Id}",ct);await ProblemContractAssertions.AssertProblem(hidden,404,"activity_not_found");
    }
}
