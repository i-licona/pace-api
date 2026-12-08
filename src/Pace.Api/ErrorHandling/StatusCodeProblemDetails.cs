using Microsoft.AspNetCore.Authentication;

namespace Pace.Api.ErrorHandling;

public static class StatusCodeProblemDetails
{
    public static IApplicationBuilder UsePaceStatusCodePages(this IApplicationBuilder app) => app.UseStatusCodePages(async status =>
    {
        var http = status.HttpContext;
        if (http.Response.StatusCode == 401 && !http.Response.Headers.ContainsKey("WWW-Authenticate"))
            await http.ChallengeAsync();
        await http.RequestServices.GetRequiredService<ApiProblemResponder>().WriteAsync(http, ErrorCatalog.Status(http.Response.StatusCode));
    });
}
