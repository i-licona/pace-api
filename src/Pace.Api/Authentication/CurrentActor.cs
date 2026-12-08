using System.Security.Claims;
using Pace.Application.Identity;
namespace Pace.Api.Authentication;

public sealed class CurrentActor(IHttpContextAccessor accessor) : ICurrentActor
{
    private ClaimsPrincipal User => accessor.HttpContext!.User;
    public string Issuer => User.FindFirstValue("iss")!;
    public string Subject => User.FindFirstValue("sub")!;
}
