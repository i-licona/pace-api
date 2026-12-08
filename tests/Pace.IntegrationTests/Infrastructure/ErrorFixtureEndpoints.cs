using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pace.Api.ErrorHandling;
using Pace.Application.Common;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class ErrorFixtureEndpoints : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapGet("/__test/protected", () => Results.NoContent()).RequireAuthorization("identity.read").ExcludeFromDescription();
            endpoints.MapGet("/__test/throw", (HttpContext context) => { throw new InvalidOperationException("SECRET-sentinel"); }).ExcludeFromDescription();
            endpoints.MapGet("/__test/status/{status:int}", (int status, HttpContext context) => { context.Response.StatusCode = status; }).ExcludeFromDescription();
            endpoints.MapGet("/__test/result/{kind}/{code}", (string kind, string code) => Result<string>.Failure(new(Enum.Parse<ErrorKind>(kind), code)).ToHttp()).ExcludeFromDescription();
            endpoints.MapGet("/__test/bad/{status:int}", (int status, HttpContext context) => { throw new BadHttpRequestException("SECRET-parser", status); }).ExcludeFromDescription();
            endpoints.MapGet("/__test/twice", async (HttpContext context, ApiProblemResponder responder) =>
            { await responder.WriteAsync(context, ErrorCatalog.Status(400)); await responder.WriteAsync(context, ErrorCatalog.Status(500)); }).ExcludeFromDescription();
            endpoints.MapGet("/__test/challenge", () => Results.Challenge()).ExcludeFromDescription();
            endpoints.MapGet("/__test/forbid", () => Results.Forbid()).ExcludeFromDescription();
            endpoints.MapMethods("/__test/head", ["HEAD"], (HttpContext context) => { context.Response.StatusCode = 404; }).ExcludeFromDescription();
            endpoints.MapGet("/__test/body", () => Results.Text("existing", statusCode: 400)).ExcludeFromDescription();
        });
    };
}
