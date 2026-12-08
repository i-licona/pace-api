using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Pace.IntegrationTests.Infrastructure;

public sealed class PaceApiFactory(
    string? connectionString = null,
    string environment = "Development", int registrationLimit = 60, Action<IServiceCollection>? configureServices = null, IDictionary<string,string?>? settings = null)
    : WebApplicationFactory<global::Program>
{
    private readonly ActivityCursorKeyFixture cursorKeys = new();
    public CapturedLogs Logs { get; } = new();
    public OidcDiscoveryFixture Oidc { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Oidc:Authority"] = "https://issuer.test/realms/pace",
            ["Authentication:Oidc:Audience"] = "pace-api",
            ["Authentication:Oidc:AllowedClientIds:0"] = "pace-flutter",
            ["RateLimiting:RegistrationPermits"] = registrationLimit.ToString(),
        }));

        builder.ConfigureAppConfiguration((_, config) => { config.AddInMemoryCollection(cursorKeys.Settings); if(settings is not null) config.AddInMemoryCollection(settings); });
        builder.ConfigureServices(services =>
        {
            services.AddLogging(logging => logging.AddProvider(Logs));
            services.AddSingleton<IStartupFilter, ErrorFixtureEndpoints>();
            services.AddSingleton<IStartupFilter, AthleteAuthorizationFixture>();
            services.AddSingleton<IStartupFilter, ActivityFoundationEndpoints>();
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options => { options.Backchannel = new HttpClient(Oidc); options.ConfigurationManager = new Microsoft.IdentityModel.Protocols.ConfigurationManager<Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration>(OidcDiscoveryFixture.Issuer + "/.well-known/openid-configuration", new Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfigurationRetriever(), new Microsoft.IdentityModel.Protocols.HttpDocumentRetriever(options.Backchannel)); });
            configureServices?.Invoke(services);
        });
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Pace"] = connectionString,
                });
            });
        }
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing) cursorKeys.Dispose();
    }

}