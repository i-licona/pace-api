using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Pace.Application.Activities;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Activities;
namespace Pace.Api.Activities;

public sealed class ProtectedActivityHistoryCursorCodec: IActivityHistoryCursorCodec,IDisposable
{
    private readonly IDataProtector protector;
    private readonly List<X509Certificate2> certificates=[];
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private sealed record Cursor(int Version,Guid IdentityId,Guid AthleteId,ActivityHistoryFilter Filter,ActivityHistoryPosition Position);
    public ProtectedActivityHistoryCursorCodec(IOptions<ActivityCursorOptions> configured,IHostEnvironment environment)
    {
        var options=configured.Value;
        var directory=options.KeyRingPath??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".aspnet","DataProtection-Keys","pace-activities");
        Directory.CreateDirectory(directory);
        if(options.ProtectionCertificatePath is {} path)certificates.Add(ActivityCursorKeyConfiguration.Load(path,options.ProtectionCertificatePassword));
        certificates.AddRange(options.PreviousDecryptionCertificates.Select(c=>ActivityCursorKeyConfiguration.Load(c.Path!,c.Password)));
        var provider=DataProtectionProvider.Create(new DirectoryInfo(directory),builder=>
        {
            builder.SetApplicationName(options.ApplicationName??$"PACE.{environment.EnvironmentName}");
            if(options.ProtectionCertificatePath is not null)builder.ProtectKeysWithCertificate(certificates[0]);
            if(certificates.Count>0)builder.UnprotectKeysWithAnyCertificate(certificates.ToArray());
        });
        protector=provider.CreateProtector("Pace.Activities.HistoryCursor.v1");
    }
    public string Encode(CurrentAthleteIdentity owner,ActivityHistoryFilter filter,ActivityHistoryPosition position)=>
        protector.Protect(JsonSerializer.Serialize(new Cursor(1,owner.IdentityId,owner.AthleteId,filter,position),Json));
    public Result<ActivityHistoryPosition> Decode(string cursor,CurrentAthleteIdentity owner,ActivityHistoryFilter filter)
    {
        try
        {
            if(cursor.Length is 0 or >4096)return Invalid();
            if(WebEncoders.Base64UrlEncode(WebEncoders.Base64UrlDecode(cursor))!=cursor)return Invalid();
            var data=JsonSerializer.Deserialize<Cursor>(protector.Unprotect(cursor),Json);
            if(data is null||data.Version!=1||data.IdentityId!=owner.IdentityId||data.AthleteId!=owner.AthleteId||data.Filter!=filter||data.Position is null||data.Position.Id==Guid.Empty||data.Position.StartedAtUtc.Offset!=TimeSpan.Zero||!ActivityTimeRules.IsRepresentable(data.Position.StartedAtUtc))return Invalid();
            return Result<ActivityHistoryPosition>.Success(data.Position);
        }
        catch(Exception e)when(e is CryptographicException or FormatException or JsonException or ArgumentException){return Invalid();}
    }
    private static Result<ActivityHistoryPosition> Invalid()=>Result<ActivityHistoryPosition>.Failure(ActivityErrors.Validation("cursor","invalid_cursor","Provide an unchanged cursor for the same owner and filters."));
    public void Dispose(){foreach(var certificate in certificates)certificate.Dispose();}
}
