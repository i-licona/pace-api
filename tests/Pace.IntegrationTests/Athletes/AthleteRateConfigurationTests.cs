using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

public sealed class AthleteRateConfigurationTests
{
    [Theory]
    [InlineData("AthleteCreatePermits",0)][InlineData("AthleteCreatePermits",-1)]
    [InlineData("AthleteReadPermits",0)][InlineData("AthleteReadPermits",-1)]
    [InlineData("AthleteUpdatePermits",0)][InlineData("AthleteUpdatePermits",-1)]
    public void Nonpositive_policy_settings_are_rejected(string key,int value)
    {
        using var factory=new PaceApiFactory();
        using var host=factory.WithWebHostBuilder(b=>b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{{"RateLimiting:"+key,value.ToString(System.Globalization.CultureInfo.InvariantCulture)}})));
        Assert.Throws<InvalidOperationException>(()=>host.CreateClient());
    }
}
