using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class ActivityCursorKeyFixture : IDisposable
{
    public string DirectoryPath { get; } = Path.Combine(Path.GetTempPath(), "pace-activity-keys-" + Guid.NewGuid().ToString("N"));
    public string Password { get; } = Guid.NewGuid().ToString("N");
    public string CertificatePath => Path.Combine(DirectoryPath, "protection.pfx");
    public ActivityCursorKeyFixture(bool expired=false)
    {
        Directory.CreateDirectory(DirectoryPath);
        Directory.CreateDirectory(Path.Combine(DirectoryPath,"ring"));
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=PACE disposable activity tests", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(expired?-3:-1), DateTimeOffset.UtcNow.AddDays(expired?-1:2));
        File.WriteAllBytes(CertificatePath, certificate.Export(X509ContentType.Pfx, Password));
    }
    public Dictionary<string,string?> Settings => new()
    {
        ["Activities:Cursor:KeyRingPath"] = Path.Combine(DirectoryPath,"ring"),
        ["Activities:Cursor:ApplicationName"] = "PACE.Tests",
        ["Activities:Cursor:ProtectionCertificatePath"] = CertificatePath,
        ["Activities:Cursor:ProtectionCertificatePassword"] = Password
    };
    public void Dispose() { if (Directory.Exists(DirectoryPath)) Directory.Delete(DirectoryPath,true); }
}
