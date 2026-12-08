using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
namespace Pace.Api.Authentication;

public sealed class BearerProblemDetailsEvents(IOptions<OidcOptions> options) : JwtBearerEvents
{
    public override Task TokenValidated(TokenValidatedContext context)
    {
        var principal = context.Principal!;
        var o = options.Value;
        bool Single(string key, Func<string, bool> predicate) => principal.FindAll(key).Select(c => c.Value).ToArray() is var values && values.Length == 1 && predicate(values[0]);
        if (!Single("iss", x => x == o.Authority && x.Length <= 512) || !Single("sub", x => !string.IsNullOrWhiteSpace(x) && x.Length <= 255)
            || !Single("typ", x => x == "Bearer") || !Single(o.ClientIdClaim, x => o.AllowedClientIds.Contains(x, StringComparer.Ordinal)))
            context.Fail("Invalid access token profile.");
        return Task.CompletedTask;
    }
    public override Task Challenge(JwtBearerChallengeContext context) { context.HttpContext.Items["authCode"] = "authentication_required"; return Task.CompletedTask; }
    public override Task Forbidden(ForbiddenContext context) { context.HttpContext.Items["authCode"] = "access_denied"; return Task.CompletedTask; }
    public override Task AuthenticationFailed(AuthenticationFailedContext context) => Task.CompletedTask;
    public static bool HasScope(System.Security.Claims.ClaimsPrincipal principal, string required)
    {
        foreach (var claim in principal.FindAll("scope").Concat(principal.FindAll("scp")))
        {
            if (claim.Value.StartsWith('['))
            {
                try { if (JsonSerializer.Deserialize<string[]>(claim.Value)?.Contains(required, StringComparer.Ordinal) == true) return true; }
                catch (JsonException) { }
            }
            else if (claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(required, StringComparer.Ordinal)) return true;
        }
        return false;
    }
}
