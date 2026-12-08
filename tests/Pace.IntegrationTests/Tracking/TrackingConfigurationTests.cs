using Microsoft.Extensions.Options;
using Pace.IntegrationTests.Infrastructure;

namespace Pace.IntegrationTests.Tracking;

public sealed class TrackingConfigurationTests
{
    [Theory]
    [InlineData("Tracking:MaxBatchPoints", "0")]
    [InlineData("Tracking:MaxBatchPoints", "101")]
    [InlineData("Tracking:RequestBodyLimitBytes", "1023")]
    [InlineData("Tracking:RequestBodyLimitBytes", "1048577")]
    [InlineData("Tracking:MaxMissingRanges", "0")]
    [InlineData("Tracking:MaxMissingRanges", "101")]
    [InlineData("Tracking:WriteLockTimeoutSeconds", "0")]
    [InlineData("Tracking:WriteLockTimeoutSeconds", "31")]
    public void Invalid_tracking_limits_fail_at_startup(string setting, string value)
    {
        using var factory = new PaceApiFactory(settings: new Dictionary<string, string?> { [setting] = value });
        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }
}
