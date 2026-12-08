using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Pace.Api.Security;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Application.Tracking;
namespace Pace.Api.Tracking;

public sealed class ProtectedTrackCursorCodec(CursorDataProtectionProvider provider) : ITrackCursorCodec
{
    private readonly IDataProtector protector = provider.CreateProtector("Pace.Tracking.PointCursor.v1");
    public string Encode(CurrentAthleteIdentity owner, Guid activityId, long lastSequence)
    {
        if (lastSequence <= 0 || activityId == Guid.Empty || owner.IdentityId == Guid.Empty || owner.AthleteId == Guid.Empty)
            throw new InvalidOperationException("Invalid tracking cursor position.");
        return protector.Protect(JsonSerializer.Serialize(new { version = 1, identityId = owner.IdentityId,
            athleteId = owner.AthleteId, activityId, lastSequence }));
    }
    public Result<long> Decode(string cursor, CurrentAthleteIdentity owner, Guid activityId)
    {
        try
        {
            if (cursor.Length == 0 || Encoding.UTF8.GetByteCount(cursor) > 4096 || WebEncoders.Base64UrlEncode(WebEncoders.Base64UrlDecode(cursor)) != cursor) return Invalid();
            using var document = JsonDocument.Parse(protector.Unprotect(cursor)); var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Invalid();
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
                if (property.Name is not ("version" or "identityId" or "athleteId" or "activityId" or "lastSequence") || !names.Add(property.Name)) return Invalid();
            if (names.Count != 5 || !root.GetProperty("version").TryGetInt32(out var version) || version != 1 ||
                !root.GetProperty("identityId").TryGetGuid(out var identity) || identity != owner.IdentityId ||
                !root.GetProperty("athleteId").TryGetGuid(out var athlete) || athlete != owner.AthleteId ||
                !root.GetProperty("activityId").TryGetGuid(out var activity) || activity != activityId ||
                !root.GetProperty("lastSequence").TryGetInt64(out var position) || position <= 0) return Invalid();
            return Result<long>.Success(position);
        }
        catch (Exception error) when (error is CryptographicException or FormatException or JsonException or ArgumentException or InvalidOperationException)
        { return Invalid(); }
    }
    private static Result<long> Invalid() => Result<long>.Failure(new(ErrorKind.Validation, "validation_error",
        [new("cursor", "invalid_cursor", "Provide an unchanged cursor for the same owner and activity.")]));
}
