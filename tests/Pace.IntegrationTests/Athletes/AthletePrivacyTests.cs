using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class AthletePrivacyTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Central_fault_path_does_not_disclose_exception_sentinel()
    {
        using var factory = new PaceApiFactory(environment: "Production"); using var client = factory.CreateClient();
        using var response = await client.GetAsync("/__test/throw", TestContext.Current.CancellationToken);
        await ProblemContractAssertions.AssertProblem(response, 500, "internal_error");
        Assert.DoesNotContain("SECRET-sentinel", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.DoesNotContain("SECRET-sentinel", string.Join("\n", factory.Logs.Messages));
    }
    [Fact]
    public async Task Real_profile_validation_and_success_do_not_log_private_payload_or_token()
    {
        var ct=TestContext.Current.CancellationToken;
        var traces=new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var listener=new System.Diagnostics.ActivityListener
        {
            ShouldListenTo=_=>true,Sample=(ref System.Diagnostics.ActivityCreationOptions<System.Diagnostics.ActivityContext> _)=>System.Diagnostics.ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped=a=>traces.Enqueue(string.Join(";",a.TagObjects.Select(t=>t.Key+"="+t.Value))+string.Join(";",a.Events.SelectMany(e=>e.Tags).Select(t=>t.Key+"="+t.Value)))
        };
        System.Diagnostics.ActivitySource.AddActivityListener(listener);
        using var factory=new PaceApiFactory(postgres.ConnectionString,environment:"Production");
        var owner=await AthleteTestData.RegisterAsync(factory,true,ct);using var client=owner.Client(factory);
        var name="PrivateAthleteSentinel";var username="a"+Guid.NewGuid().ToString("N")[..20];
        using var request=new HttpRequestMessage(HttpMethod.Post,"/api/v1/athletes")
        {Content=System.Net.Http.Json.JsonContent.Create(new{username,displayName=name,heightCm=183.27m,weightKg=73.91m})};
        using var created=await client.SendAsync(request,ct);Assert.Equal(201,(int)created.StatusCode);
        using var invalid=await UpdateAthleteEndpointTests.Patch(client,"{\"displayName\":\"PrivateAthleteSentinel\",\"weightKg\":399.91}",created.Headers.ETag!.ToString());
        await ProblemContractAssertions.AssertProblem(invalid,422,"validation_error");
        var body=await invalid.Content.ReadAsStringAsync(ct);var diagnostics=string.Join("\n",factory.Logs.Messages)+string.Join("\n",traces);
        foreach(var sentinel in new[]{name,username,"183.27","73.91","399.91",client.DefaultRequestHeaders.Authorization!.Parameter!})
        {Assert.DoesNotContain(sentinel,body);Assert.DoesNotContain(sentinel,diagnostics);}
    }

}
