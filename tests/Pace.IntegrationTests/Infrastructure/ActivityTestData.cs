using System.Net.Http.Json;
using System.Text.Json;
namespace Pace.IntegrationTests.Infrastructure;

public sealed record ActivityTestData(AthleteTestData Identity, Guid AthleteId)
{
    public static async Task<ActivityTestData> RegisterAsync(PaceApiFactory factory,CancellationToken ct)
    {
        var identity = await AthleteTestData.RegisterAsync(factory,true,ct);
        using var client=identity.Client(factory);
        using var response=await client.PostAsJsonAsync("/api/v1/athletes",new { username="a"+Guid.NewGuid().ToString("N")[..20],displayName="Running athlete" },ct);
        Assert.Equal(201,(int)response.StatusCode);
        return new(identity,(await response.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid());
    }
    public HttpClient Client(PaceApiFactory factory)=>Identity.Client(factory);
}
