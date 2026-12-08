using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Pace.Api.ErrorHandling;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class KestrelErrorFixture : IAsyncDisposable
{
    private readonly WebApplication app;
    public HttpClient Client { get; }
    private KestrelErrorFixture(WebApplication application) { app = application; Client = new() { BaseAddress = new Uri(app.Urls.Single()) }; }
    public static async Task<KestrelErrorFixture> StartAsync(CancellationToken ct)
    {
        var builder = WebApplication.CreateBuilder(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddProblemDetailsConfiguration(); var app = builder.Build(); app.UseExceptionHandler();
        app.MapGet("/started", async (Microsoft.AspNetCore.Http.HttpContext context) =>
        {
            await Microsoft.AspNetCore.Http.HttpResponseWritingExtensions.WriteAsync(context.Response, "started", context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted); throw new InvalidOperationException("SECRET-started");
        });
        await app.StartAsync(ct); return new(app);
    }
    public async ValueTask DisposeAsync() { Client.Dispose(); await app.DisposeAsync(); }
}
