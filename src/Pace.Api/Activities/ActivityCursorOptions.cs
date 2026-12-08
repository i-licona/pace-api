namespace Pace.Api.Activities;

public sealed class ActivityCursorCertificateOptions
{
    public string? Path{get;set;}
    public string? Password{get;set;}
}
public sealed class ActivityCursorOptions
{
    public string? KeyRingPath{get;set;}
    public string? ApplicationName{get;set;}
    public string? ProtectionCertificatePath{get;set;}
    public string? ProtectionCertificatePassword{get;set;}
    public List<ActivityCursorCertificateOptions> PreviousDecryptionCertificates{get;set;}=[];
}
