using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Pace.Application.Activities;
namespace Pace.Api.Activities;

public static class ActivityCursorKeyConfiguration
{
    public static IServiceCollection AddActivityCursorProtection(this IServiceCollection services,IConfiguration configuration,IHostEnvironment environment)
    {
        services.AddOptions<ActivityCursorOptions>().Bind(configuration.GetSection("Activities:Cursor"))
            .Validate(o=>Valid(o,environment.IsProduction()),"Configure a durable cursor key ring and readable protection/decryption certificates with private keys.").ValidateOnStart();
        services.AddSingleton<Pace.Api.Security.CursorDataProtectionProvider>();
        services.AddSingleton<IActivityHistoryCursorCodec>(provider => new ProtectedActivityHistoryCursorCodec(provider.GetRequiredService<Pace.Api.Security.CursorDataProtectionProvider>()));
        services.AddSingleton<Pace.Application.Tracking.ITrackCursorCodec, Pace.Api.Tracking.ProtectedTrackCursorCodec>();
        return services;
    }
    private static bool Valid(ActivityCursorOptions options,bool production)
    {
        if(production&&(string.IsNullOrWhiteSpace(options.KeyRingPath)||string.IsNullOrWhiteSpace(options.ProtectionCertificatePath)))return false;
        if(options.ApplicationName is not null&&string.IsNullOrWhiteSpace(options.ApplicationName))return false;
        try
        {
            if(options.KeyRingPath is {} path)
            {
                if(!Path.IsPathFullyQualified(path)||!Directory.Exists(path))return false;
                _=Directory.EnumerateFiles(path).Take(1).ToArray();
                using var probe=new FileStream(Path.Combine(path,".probe-"+Guid.NewGuid().ToString("N")),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
            }
            if(options.ProtectionCertificatePath is {} certificate){using var loaded=Load(certificate,options.ProtectionCertificatePassword);if(!PrivateKeyUsable(loaded))return false;}
            foreach(var prior in options.PreviousDecryptionCertificates){if(prior.Path is null)return false;using var loaded=Load(prior.Path,prior.Password);if(!PrivateKeyUsable(loaded))return false;}
            return true;
        }
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or CryptographicException or ArgumentException){return false;}
    }
    private static bool PrivateKeyUsable(X509Certificate2 certificate)
    {
        if(!certificate.HasPrivateKey)return false;
        using var publicKey=certificate.GetRSAPublicKey();using var privateKey=certificate.GetRSAPrivateKey();
        return publicKey is not null&&privateKey is not null;
    }
    internal static X509Certificate2 Load(string path,string? password)=>X509CertificateLoader.LoadPkcs12FromFile(path,password,OperatingSystem.IsMacOS()?X509KeyStorageFlags.DefaultKeySet:X509KeyStorageFlags.EphemeralKeySet);
}
