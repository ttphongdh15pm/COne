using COne.Api.Authentication;
using COne.Api.Endpoints;
using COne.Api.Jobs;
using COne.Api.Storage;
using COne.Application;
using COne.Application.Communities;
using COne.Infrastructure;
using COne.Infrastructure.Jobs;
using COne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddConeAuthentication(builder.Configuration);
builder.Services.AddUploadLimits(builder.Configuration);
builder.Services.AddConeJobs(builder.Configuration, prepareSchema: false);
builder.Services.AddJobsDashboard(builder.Configuration);
builder.Services.AddSingleton<CoverImages>();
builder.Services.AddSingleton<PostFiles>();
builder.Services.AddSingleton(new CommunityLimits(builder.Configuration.GetValue("Communities:MaxPerUser", 5)));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

// Liveness: process is up. Readiness: dependencies (database) are reachable.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();

app.MapJobsDashboard();
app.MapMetaEndpoints();
app.MapMeEndpoints();
app.MapCommunityEndpoints();
app.MapCommunityCoverEndpoints();
app.MapChannelEndpoints();
app.MapMemberEndpoints();
app.MapContentEndpoints();
app.MapPostEndpoints();

app.Run();

/// <summary>Exposed for WebApplicationFactory in integration tests.</summary>
public partial class Program
{
}
