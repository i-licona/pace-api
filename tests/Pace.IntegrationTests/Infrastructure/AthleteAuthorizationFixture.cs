using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Pace.Application.Identity;
using Pace.Api.ErrorHandling;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class AthleteAuthorizationFixture : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(endpoints => endpoints.MapGet("/__test/athletes/self", async (ICurrentIdentityResolver resolver, CancellationToken ct) =>
            (await resolver.ResolveAsync(ct)).ToHttp()).RequireAuthorization("athletes.self").ExcludeFromDescription());
    };
}
