using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pace.Api.Authentication;
using Pace.Infrastructure.Persistence;
namespace Pace.IntegrationTests.Infrastructure;

public sealed class DependencyConfigurationTests
{
    [Fact]
    public async Task Factory_and_scoped_context_share_provider_and_request_services_resolve()
    {
        using var factory = new PaceApiFactory("Host=localhost;Database=pace_fixture;Username=pace_fixture");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        await using var other = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<PaceDbContext>>().CreateDbContextAsync(TestContext.Current.CancellationToken);
        Assert.Equal(db.Database.ProviderName, other.Database.ProviderName);
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<Pace.Application.Identity.RegisterIdentity.RegisterIdentityHandler>());
    }
    [Fact]
    public void Static_options_reject_insecure_or_incomplete_profiles_without_network()
    {
        var options = new OidcOptions(); Assert.False(OidcOptions.Valid(options, true));
        options.Authority = "https://issuer"; options.Audience = "api"; options.AllowedClientIds = ["native"];
        Assert.True(OidcOptions.Valid(options, true));
        options.RequireHttpsMetadata = false; Assert.False(OidcOptions.Valid(options, true));
        options.RequireHttpsMetadata = true; options.ClockSkewSeconds = 121; Assert.False(OidcOptions.Valid(options, true));
        options.ClockSkewSeconds = 60; options.AccessTokenProfile = "unknown"; Assert.False(OidcOptions.Valid(options, true));
    }

    [Fact]
    public async Task Missing_auth_configuration_fails_host_start_without_discovery()
    {
        var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(new Microsoft.AspNetCore.Builder.WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration.Sources.Clear();
        builder.Services.AddPaceAuthentication(builder.Configuration, builder.Environment);
        await using var app = builder.Build();
        await Assert.ThrowsAsync<OptionsValidationException>(() => app.StartAsync(TestContext.Current.CancellationToken));
    }
}
