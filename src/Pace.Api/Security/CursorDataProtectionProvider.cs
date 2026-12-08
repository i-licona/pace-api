using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Pace.Api.Activities;
namespace Pace.Api.Security;

public sealed class CursorDataProtectionProvider : IDataProtectionProvider, IDisposable
{
    private readonly IDataProtectionProvider provider;
    private readonly List<X509Certificate2> certificates = [];
    public CursorDataProtectionProvider(IOptions<ActivityCursorOptions> configured, IHostEnvironment environment)
    {
        var options=configured.Value;
        var directory=options.KeyRingPath??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".aspnet","DataProtection-Keys","pace-activities");
        Directory.CreateDirectory(directory);
        if(options.ProtectionCertificatePath is {} path)certificates.Add(ActivityCursorKeyConfiguration.Load(path,options.ProtectionCertificatePassword));
        certificates.AddRange(options.PreviousDecryptionCertificates.Select(c=>ActivityCursorKeyConfiguration.Load(c.Path!,c.Password)));
        provider=DataProtectionProvider.Create(new DirectoryInfo(directory),builder=>
        {
            builder.SetApplicationName(options.ApplicationName??$"PACE.{environment.EnvironmentName}");
            if(options.ProtectionCertificatePath is not null)builder.ProtectKeysWithCertificate(certificates[0]);
            if(certificates.Count>0)builder.UnprotectKeysWithAnyCertificate(certificates.ToArray());
        });
    }
    public IDataProtector CreateProtector(string purpose) => provider.CreateProtector(purpose);
    public void Dispose()
    {
        if (provider is IDisposable disposable) disposable.Dispose();
        foreach (var certificate in certificates) certificate.Dispose();
    }
}
