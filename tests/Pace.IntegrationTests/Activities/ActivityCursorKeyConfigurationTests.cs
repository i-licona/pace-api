using Microsoft.Extensions.Options;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

public sealed class ActivityCursorKeyConfigurationTests
{
    [Theory]
    [InlineData("KeyRingPath",null)][InlineData("KeyRingPath","relative")][InlineData("ProtectionCertificatePath",null)]
    [InlineData("ProtectionCertificatePath","/not/a/certificate")][InlineData("ProtectionCertificatePassword","wrong-private-password")][InlineData("ApplicationName","")]
    public void Production_rejects_invalid_key_configuration_without_secret_details(string key,string? value)
    {
        using var keys=new ActivityCursorKeyFixture();var settings=keys.Settings;settings["Activities:Cursor:"+key]=value;
        using var factory=new PaceApiFactory(environment:"Production",settings:settings);
        var error=Assert.Throws<OptionsValidationException>(()=>factory.CreateClient());Assert.DoesNotContain("wrong-private-password",error.Message);Assert.DoesNotContain(keys.Password,error.Message);
    }
}
