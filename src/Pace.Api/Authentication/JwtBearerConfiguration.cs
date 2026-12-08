using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Pace.Application.Identity;
namespace Pace.Api.Authentication;

public static class JwtBearerConfiguration
{
    public static IServiceCollection AddPaceAuthentication(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<OidcOptions>().Bind(configuration.GetSection("Authentication:Oidc"))
            .Validate(o => OidcOptions.Valid(o, environment.IsProduction()), "Configure a valid external OIDC authority, audience, profile and client allowlist.").ValidateOnStart();
        services.AddHttpContextAccessor(); services.AddScoped<ICurrentActor, CurrentActor>();
        services.AddScoped<BearerProblemDetailsEvents>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<IOptions<OidcOptions>>((jwt, configured) =>
        {
            var o = configured.Value;
            jwt.Authority = o.Authority; jwt.Audience = o.Audience; jwt.RequireHttpsMetadata = o.RequireHttpsMetadata;
            jwt.MapInboundClaims = false; jwt.IncludeErrorDetails = false; jwt.EventsType = typeof(BearerProblemDetailsEvents);
            jwt.TokenValidationParameters = new()
            {
                ValidateIssuer = true,
                ValidIssuer = o.Authority,
                ValidateAudience = true,
                ValidAudience = o.Audience,
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                RequireExpirationTime = true,
                ValidateLifetime = true,
                ValidAlgorithms = o.AllowedAlgorithms,
                ClockSkew = TimeSpan.FromSeconds(o.ClockSkewSeconds)
            };
        });
        services.AddAuthorization();
        services.AddOptions<AuthorizationOptions>().Configure<IOptions<OidcOptions>>((auth, configured) =>
        {
            auth.AddPolicy("tracking.self", p => p.RequireAuthenticatedUser());
            auth.AddPolicy("activities.self", p => p.RequireAuthenticatedUser());
            auth.AddPolicy("athletes.self", p => p.RequireAuthenticatedUser());
            auth.AddPolicy("identity.register", p => p.RequireAuthenticatedUser().AddRequirements(new ScopeRequirement(configured.Value.RegisterScope)));
            auth.AddPolicy("identity.read", p => p.RequireAuthenticatedUser().AddRequirements(new ScopeRequirement(configured.Value.ReadScope)));
        });
        services.AddSingleton<IAuthorizationHandler, ScopeAuthorizationHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemDetailsAuthorizationResultHandler>();
        // Authentication framework diagnostics can include exception messages from token parsing.
        services.AddLogging(logging => logging.AddFilter("Microsoft.AspNetCore.Authentication", LogLevel.None)
            .AddFilter("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", LogLevel.None)
            .AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None)
            .AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None).AddFilter("Npgsql", LogLevel.None));
        return services;
    }
}
public sealed record ScopeRequirement(string Scope) : IAuthorizationRequirement;
public sealed class ScopeAuthorizationHandler : AuthorizationHandler<ScopeRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ScopeRequirement requirement)
    { if (BearerProblemDetailsEvents.HasScope(context.User, requirement.Scope)) context.Succeed(requirement); return Task.CompletedTask; }
}
