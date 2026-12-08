using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pace.Application.Athletes;
using System.Text.Json;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class CreateAthleteEndpointTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Creates_private_normalized_profile_and_rejects_duplicates()
    {
        var ct=TestContext.Current.CancellationToken;
        using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await AthleteTestData.RegisterAsync(factory,true,ct); using var client=owner.Client(factory);
        var username="a"+Guid.NewGuid().ToString("N")[..20];
        using var response=await client.PostAsJsonAsync("/api/v1/athletes",new {username=username.ToUpperInvariant(),displayName=" "+new string('a',60)+" "},ct);
        Assert.Equal(201,(int)response.StatusCode); Assert.Equal("/api/v1/athletes/me",response.Headers.Location?.ToString());
        Assert.NotNull(response.Headers.ETag); Assert.False(response.Headers.ETag.IsWeak); Assert.True(response.Headers.CacheControl?.NoStore);
        var json=await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(username,json.GetProperty("username").GetString()); Assert.Equal(60,json.GetProperty("displayName").GetString()!.Length);
        Assert.Equal("Kilometers",json.GetProperty("preferredDistanceUnit").GetString()); Assert.Equal(JsonValueKind.Null,json.GetProperty("weightKg").ValueKind);
        Assert.False(json.TryGetProperty("identityId",out _)); Assert.False(json.TryGetProperty("version",out _));
        using var duplicate=await client.PostAsJsonAsync("/api/v1/athletes",new {username,displayName="Runner"},ct);
        await ProblemContractAssertions.AssertProblem(duplicate,409,"athlete_already_exists");
        var other=await AthleteTestData.RegisterAsync(factory,true,ct); using var otherClient=other.Client(factory);
        using var collision=await otherClient.PostAsJsonAsync("/api/v1/athletes",new {username,displayName="Runner"},ct);
        await ProblemContractAssertions.AssertProblem(collision,409,"username_already_taken");
    }
    [Theory]
    [InlineData("{}",422)]
    [InlineData("{\"username\":\"admin\",\"displayName\":\"Runner\"}",422)]
    [InlineData("{\"username\":\"runner\",\"displayName\":\"Runner\",\"heightCm\":82.500}",422)]
    [InlineData("{\"username\":\"runner\",\"displayName\":\"Runner\",\"preferredDistanceUnit\":null}",422)]
    [InlineData("{\"username\":\"runner\",\"displayName\":\"Runner\",\"preferredDistanceUnit\":\"Other\"}",422)]
    [InlineData("{\"username\":1}",400)]
    [InlineData("{\"username\":\"one\",\"username\":\"two\"}",400)]
    [InlineData("{\"identityId\":\"forged\"}",400)]
    [InlineData("null",400)]
    public async Task Invalid_create_is_normalized(string body,int status)
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await AthleteTestData.RegisterAsync(factory,true,ct);using var client=owner.Client(factory);
        using var response=await client.PostAsync("/api/v1/athletes",new StringContent(body,System.Text.Encoding.UTF8,"application/json"),ct);
        var problem=await ProblemContractAssertions.AssertProblem(response,status,status==422?"validation_error":"invalid_request");
        if(status==422){Assert.NotEmpty(problem.GetProperty("errors").EnumerateObject());Assert.NotEmpty(problem.GetProperty("validationErrors").EnumerateArray());}
        await using var scope=factory.Services.CreateAsyncScope();var repo=scope.ServiceProvider.GetRequiredService<IAthleteRepository>();
        Assert.Null((await repo.FindByOwnerAsync(owner.IdentityId,ct)).Value);
    }
}
