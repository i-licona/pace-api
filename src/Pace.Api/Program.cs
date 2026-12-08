using Pace.Application;
using Pace.Api.Activities;
using Pace.Api.Tracking;
using Pace.Api.Endpoints;
using Pace.Api.ErrorHandling;
using Pace.Api.Observability;
using Pace.Infrastructure;
using Pace.Api.Authentication;
using Pace.Api.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddTrackingConfiguration(builder.Configuration);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddProblemDetailsConfiguration();
builder.Services.AddPaceObservability(builder.Configuration);
builder.Services.AddPaceAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddPaceRateLimiting(builder.Configuration);
builder.Services.AddPaceOpenApi();
builder.Services.AddActivityCursorProtection(builder.Configuration,builder.Environment);

var app = builder.Build();

app.UseRequestCorrelation();
app.UseExceptionHandler();
app.UsePaceStatusCodePages();

app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapIdentityEndpoints();
app.MapAthleteEndpoints();
app.MapActivityEndpoints();
app.MapTrackingEndpoints();
app.MapHealthEndpoints();
app.MapSystemEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.Run();

public partial class Program;
