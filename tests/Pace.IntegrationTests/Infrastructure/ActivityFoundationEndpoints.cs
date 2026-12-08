using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using Pace.Api.ErrorHandling;
using Pace.Application.Athletes;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class ActivityFoundationEndpoints:IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)=>app=>
    {
        next(app);
        app.UseEndpoints(e=>e.MapGet("/__test/activities/self",async(ICurrentAthleteResolver resolver,CancellationToken ct)=>(await resolver.ResolveAsync(ct)).ToHttp())
            .RequireAuthorization("activities.self").ExcludeFromDescription());
    };
}
