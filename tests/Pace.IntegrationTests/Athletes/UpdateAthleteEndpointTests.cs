using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class UpdateAthleteEndpointTests(PostgresFixture postgres)
{
    internal static async Task<(PaceApiFactory Factory,HttpClient Client,string Tag,JsonElement Profile,AthleteTestData Owner)> Setup(PostgresFixture postgres)
    {
        var ct=TestContext.Current.CancellationToken;var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await AthleteTestData.RegisterAsync(factory,true,ct);var client=owner.Client(factory);
        using var created=await client.PostAsJsonAsync("/api/v1/athletes",new{username="a"+Guid.NewGuid().ToString("N")[..20],displayName="Original name",heightCm=180m,weightKg=75m},ct);
        Assert.Equal(201,(int)created.StatusCode);
        return(factory,client,created.Headers.ETag!.ToString(),await created.Content.ReadFromJsonAsync<JsonElement>(ct),owner);
    }
    internal static async Task<HttpResponseMessage> Patch(HttpClient client,string body,string? tag)
    {
        using var request=new HttpRequestMessage(HttpMethod.Patch,"/api/v1/athletes/me"){Content=new StringContent(body,Encoding.UTF8,"application/json")};
        if(tag is not null)request.Headers.TryAddWithoutValidation("If-Match",tag);
        return await client.SendAsync(request,TestContext.Current.CancellationToken);
    }
    [Fact]
    public async Task Partial_change_clear_noop_and_stale_revision_are_atomic()
    {
        var setup=await Setup(postgres);using var factory=setup.Factory;using var client=setup.Client;var ct=TestContext.Current.CancellationToken;
        using var updated=await Patch(client,"{\"displayName\":\" Updated name \",\"weightKg\":null}",setup.Tag);
        Assert.Equal(200,(int)updated.StatusCode);Assert.NotEqual(setup.Tag,updated.Headers.ETag?.ToString());
        var profile=await updated.Content.ReadFromJsonAsync<JsonElement>(ct);Assert.Equal("Updated name",profile.GetProperty("displayName").GetString());
        Assert.Equal(180m,profile.GetProperty("heightCm").GetDecimal());Assert.Equal(JsonValueKind.Null,profile.GetProperty("weightKg").ValueKind);
        Assert.Equal(setup.Profile.GetProperty("id").GetString(),profile.GetProperty("id").GetString());Assert.Equal(setup.Profile.GetProperty("createdAtUtc").GetString(),profile.GetProperty("createdAtUtc").GetString());
        using var noop=await Patch(client,"{\"displayName\":\"Updated name\"}",updated.Headers.ETag!.ToString());
        Assert.Equal(200,(int)noop.StatusCode);Assert.Equal(updated.Headers.ETag,noop.Headers.ETag);Assert.Equal(profile.GetRawText(),(await noop.Content.ReadFromJsonAsync<JsonElement>(ct)).GetRawText());
        using var stale=await Patch(client,"{\"weightKg\":90}",setup.Tag);await ProblemContractAssertions.AssertProblem(stale,412,"athlete_concurrency_conflict");Assert.Null(stale.Headers.ETag);
        using var invalid=await Patch(client,"{\"displayName\":\"Different\",\"weightKg\":90.000}",updated.Headers.ETag!.ToString());await ProblemContractAssertions.AssertProblem(invalid,422,"validation_error");
        using var read=await client.GetAsync("/api/v1/athletes/me",ct);Assert.Equal(profile.GetRawText(),(await read.Content.ReadFromJsonAsync<JsonElement>(ct)).GetRawText());
        using var restarted=new PaceApiFactory(postgres.ConnectionString);using var reader=setup.Owner.Client(restarted);
        using var persisted=await reader.GetAsync("/api/v1/athletes/me",ct);Assert.Equal(updated.Headers.ETag,persisted.Headers.ETag);
        Assert.Equal(profile.GetRawText(),(await persisted.Content.ReadFromJsonAsync<JsonElement>(ct)).GetRawText());
    }
    [Theory]
    [InlineData("{}",422)] [InlineData("null",400)] [InlineData("[]",400)] [InlineData("{",400)]
    [InlineData("{\"displayName\":null}",422)] [InlineData("{\"preferredDistanceUnit\":null}",422)]
    [InlineData("{\"heightCm\":\"180\"}",400)] [InlineData("{\"id\":\"forged\"}",400)]
    [InlineData("{\"version\":\"forged\"}",400)] [InlineData("{\"weightKg\":70,\"weightKg\":80}",400)]
    public async Task Rejects_invalid_patch_without_mutation(string body,int status)
    {
        var setup=await Setup(postgres);using var factory=setup.Factory;using var client=setup.Client;
        using var response=await Patch(client,body,setup.Tag);await ProblemContractAssertions.AssertProblem(response,status,status==422?"validation_error":"invalid_request");
        using var read=await client.GetAsync("/api/v1/athletes/me",TestContext.Current.CancellationToken);Assert.Equal(setup.Tag,read.Headers.ETag!.ToString());
    }
    [Theory]
    [InlineData(null,428)] [InlineData("*",400)] [InlineData("garbage",400)]
    [InlineData("\"one\", \"two\"",400)] [InlineData("W/\"current\"",412)] [InlineData("\"unknown\"",412)]
    [InlineData("\"athlete-0123456789ABCDEF0123456789ABCDEF\"",412)]
    public async Task Requires_one_exact_strong_revision(string? tag,int status)
    {
        var setup=await Setup(postgres);using var factory=setup.Factory;using var client=setup.Client;
        using var response=await Patch(client,"{\"weightKg\":80}",tag);
        await ProblemContractAssertions.AssertProblem(response,status,status==428?"precondition_required":status==400?"invalid_request":"athlete_concurrency_conflict");
    }
    [Fact]
    public async Task Present_empty_revision_is_invalid_even_when_HttpClient_would_omit_it()
    {
        var setup=await Setup(postgres);using var factory=setup.Factory;using var client=setup.Client;
        var context=await factory.Server.SendAsync(c=>
        {
            c.Request.Method="PATCH";c.Request.Path="/api/v1/athletes/me";
            c.Request.Headers["Authorization"]=client.DefaultRequestHeaders.Authorization!.ToString();
            c.Request.Headers["If-Match"]="";c.Request.ContentType="application/json";
            var body=Encoding.UTF8.GetBytes("{\"weightKg\":80}");TestRequestBody.Set(c,new MemoryStream(body),body.Length);
        },TestContext.Current.CancellationToken);
        Assert.Equal(400,context.Response.StatusCode);
    }

}
