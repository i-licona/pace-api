using System.Security.Cryptography;
using Pace.Api.Security;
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
    private readonly CursorDataProtectionProvider provider;
    private readonly bool ownsProvider;
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private sealed record Cursor(int Version,Guid IdentityId,Guid AthleteId,ActivityHistoryFilter Filter,ActivityHistoryPosition Position);
    public ProtectedActivityHistoryCursorCodec(IOptions<ActivityCursorOptions> configured,IHostEnvironment environment)
        : this(new CursorDataProtectionProvider(configured, environment), true) { }
    public ProtectedActivityHistoryCursorCodec(CursorDataProtectionProvider provider) : this(provider, false) { }
    private ProtectedActivityHistoryCursorCodec(CursorDataProtectionProvider provider, bool ownsProvider)
    {
        this.provider = provider; this.ownsProvider = ownsProvider;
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
    public void Dispose(){if(ownsProvider)provider.Dispose();}
}
