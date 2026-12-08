using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Pace.Api.ErrorHandling;
namespace Pace.Api.Authentication;

public sealed class ProblemDetailsAuthorizationResultHandler(ApiProblemResponder responder) : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler standard = new();
    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult result)
    {
        await standard.HandleAsync(next, context, policy, result);
        if (result.Succeeded) return;
        if (result.Forbidden)
        {
            var scopes = result.AuthorizationFailure?.FailedRequirements.OfType<ScopeRequirement>().Select(x => x.Scope).ToArray();
            if (scopes is { Length: > 0 }) context.Response.Headers.Append("WWW-Authenticate", $"Bearer error=\"insufficient_scope\", scope=\"{string.Join(' ', scopes)}\"");
        }
        await responder.WriteAsync(context, ErrorCatalog.Status(result.Challenged ? 401 : 403));
    }
}
