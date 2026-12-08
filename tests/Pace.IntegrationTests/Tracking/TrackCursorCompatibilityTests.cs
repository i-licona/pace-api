using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Pace.Application.Activities;
using Pace.Application.Athletes;
using Pace.Application.Tracking;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Tracking;

public sealed class TrackCursorCompatibilityTests
{
    [Fact]
    public void Legacy_activity_payload_and_purpose_survive_shared_provider_extraction()
    {
        using var keys = new ActivityCursorKeyFixture();
        using var certificate = X509CertificateLoader.LoadPkcs12FromFile(keys.CertificatePath, keys.Password,
            OperatingSystem.IsMacOS() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.EphemeralKeySet);
        var legacy = DataProtectionProvider.Create(new DirectoryInfo(Path.Combine(keys.DirectoryPath, "ring")), builder =>
            builder.SetApplicationName("PACE.Tests").ProtectKeysWithCertificate(certificate).UnprotectKeysWithAnyCertificate(certificate));
        var owner = new CurrentAthleteIdentity(Guid.NewGuid(), Guid.NewGuid());
        var filter = new ActivityHistoryFilter(null, null, null);
        var position = new ActivityHistoryPosition(DateTimeOffset.Parse("2026-12-01T12:00:00Z"), Guid.NewGuid());
        var token = legacy.CreateProtector("Pace.Activities.HistoryCursor.v1").Protect(JsonSerializer.Serialize(
            new { version = 1, identityId = owner.IdentityId, athleteId = owner.AthleteId, filter, position }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        using var factory = new PaceApiFactory(settings: keys.Settings);
        var activity = factory.Services.GetRequiredService<IActivityHistoryCursorCodec>();
        Assert.Equal(position, activity.Decode(token, owner, filter).Value);
        var tracking = factory.Services.GetRequiredService<ITrackCursorCodec>(); var id = Guid.NewGuid();
        Assert.False(tracking.Decode(token, owner, id).IsSuccess);
        var pointToken = tracking.Encode(owner, id, 1);
        Assert.False(activity.Decode(pointToken, owner, filter).IsSuccess);
        Assert.False(tracking.Decode(pointToken, owner, Guid.NewGuid()).IsSuccess);
        Assert.False(tracking.Decode(pointToken, new(Guid.NewGuid(), Guid.NewGuid()), id).IsSuccess);
        using var restarted = new PaceApiFactory(settings: keys.Settings);
        Assert.Equal(1, restarted.Services.GetRequiredService<ITrackCursorCodec>().Decode(pointToken, owner, id).Value);
    }
    [Fact]
    public void Tracking_tokens_survive_expired_prior_certificate_rotation_and_use_the_new_key()
    {
        using var old = new ActivityCursorKeyFixture(expired: true); using var next = new ActivityCursorKeyFixture();
        var owner = new CurrentAthleteIdentity(Guid.NewGuid(), Guid.NewGuid()); var activity = Guid.NewGuid();
        using var first = new PaceApiFactory(settings: old.Settings);
        var original = first.Services.GetRequiredService<ITrackCursorCodec>().Encode(owner, activity, 1);
        var settings = next.Settings; settings["Activities:Cursor:KeyRingPath"] = Path.Combine(old.DirectoryPath, "ring");
        settings["Activities:Cursor:PreviousDecryptionCertificates:0:Path"] = old.CertificatePath;
        settings["Activities:Cursor:PreviousDecryptionCertificates:0:Password"] = old.Password;
        using var active = X509CertificateLoader.LoadPkcs12FromFile(next.CertificatePath, next.Password);
        using var prior = X509CertificateLoader.LoadPkcs12FromFile(old.CertificatePath, old.Password);
        var services = new ServiceCollection(); services.AddDataProtection().SetApplicationName("PACE.Tests")
            .PersistKeysToFileSystem(new DirectoryInfo(settings["Activities:Cursor:KeyRingPath"]!))
            .ProtectKeysWithCertificate(active).UnprotectKeysWithAnyCertificate(active, prior);
        Guid newKey;
        using (var provider = services.BuildServiceProvider()) newKey = provider.GetRequiredService<IKeyManager>().CreateNewKey(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(90)).KeyId;
        using var second = new PaceApiFactory(settings: settings); var codec = second.Services.GetRequiredService<ITrackCursorCodec>();
        Assert.Equal(1, codec.Decode(original, owner, activity).Value);
        var current = codec.Encode(owner, activity, 2);
        Assert.Equal(newKey, new Guid(WebEncoders.Base64UrlDecode(current).AsSpan(4, 16)));
        using var restarted = new PaceApiFactory(settings: settings);
        Assert.Equal(2, restarted.Services.GetRequiredService<ITrackCursorCodec>().Decode(current, owner, activity).Value);
    }

    [Theory]
    [InlineData("version")]
    [InlineData("position")]
    [InlineData("extra")]
    [InlineData("duplicate")]
    public void Authenticated_but_invalid_cursor_contracts_fail_closed(string defect)
    {
        using var keys = new ActivityCursorKeyFixture(); using var factory = new PaceApiFactory(settings: keys.Settings);
        var owner = new CurrentAthleteIdentity(Guid.NewGuid(), Guid.NewGuid()); var activity = Guid.NewGuid();
        var payload = JsonSerializer.Serialize(new { version = defect == "version" ? 2 : 1, identityId = owner.IdentityId,
            athleteId = owner.AthleteId, activityId = activity, lastSequence = defect == "position" ? 0 : 1 });
        if (defect == "extra") payload = payload[..^1] + ",\"extra\":true}";
        if (defect == "duplicate") payload = payload[..^1] + ",\"version\":1}";
        var token = factory.Services.GetRequiredService<Pace.Api.Security.CursorDataProtectionProvider>().CreateProtector("Pace.Tracking.PointCursor.v1").Protect(payload);
        Assert.False(factory.Services.GetRequiredService<ITrackCursorCodec>().Decode(token, owner, activity).IsSuccess);
    }

}
