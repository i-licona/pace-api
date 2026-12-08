using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Pace.Application.Activities;
using Pace.Application.Athletes;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Activities;

public sealed class ActivityCursorIsolationTests
{
    [Fact]
    public void Cursor_purpose_environment_version_and_shape_fail_closed_without_private_details()
    {
        using var keys=new ActivityCursorKeyFixture();var settings=keys.Settings;
        using var first=new PaceApiFactory(settings:settings);var codec=first.Services.GetRequiredService<IActivityHistoryCursorCodec>();
        var owner=new CurrentAthleteIdentity(Guid.NewGuid(),Guid.NewGuid());var filter=new ActivityHistoryFilter(null,null,null);var position=new ActivityHistoryPosition(StartActivityEndpointTests.Now(),Guid.NewGuid());
        var valid=codec.Encode(owner,filter,position);Assert.Equal(position,codec.Decode(valid,owner,filter).Value);
        var otherSettings=keys.Settings;otherSettings["Activities:Cursor:ApplicationName"]="PACE.OtherEnvironment";
        using var other=new PaceApiFactory(settings:otherSettings);Assert.Equal("validation_error",other.Services.GetRequiredService<IActivityHistoryCursorCodec>().Decode(valid,owner,filter).Error?.Code);
        using var certificate=X509CertificateLoader.LoadPkcs12FromFile(keys.CertificatePath,keys.Password);
        var provider=DataProtectionProvider.Create(new DirectoryInfo(Path.Combine(keys.DirectoryPath,"ring")),b=>b.SetApplicationName("PACE.Tests").ProtectKeysWithCertificate(certificate).UnprotectKeysWithAnyCertificate(certificate));
        foreach(var token in new[]{provider.CreateProtector("wrong-purpose").Protect("{}"),provider.CreateProtector("Pace.Activities.HistoryCursor.v1").Protect(JsonSerializer.Serialize(new{version=2,identityId=owner.IdentityId,athleteId=owner.AthleteId,filter,position},new JsonSerializerOptions(JsonSerializerDefaults.Web))),provider.CreateProtector("Pace.Activities.HistoryCursor.v1").Protect("{}")})
            Assert.Equal("validation_error",codec.Decode(token,owner,filter).Error?.Code);
    }
}
