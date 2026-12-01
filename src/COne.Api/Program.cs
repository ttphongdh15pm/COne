using System.Threading.RateLimiting;
using COne.Api.Authentication;
using COne.Api.Endpoints;
using COne.Api.Jobs;
using COne.Api.Realtime;
using COne.Api.Storage;
using COne.Application;
using COne.Application.Communities;
using COne.Application.Notifications;
using COne.Application.Posts;
using COne.Contracts.Posts;
using COne.Infrastructure;
using COne.Infrastructure.Jobs;
using COne.Infrastructure.Persistence;
using COne.Infrastructure.Realtime;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddConeAuthentication(builder.Configuration);
builder.Services.AddUploadLimits(builder.Configuration);
builder.Services.AddConeJobs(builder.Configuration, prepareSchema: false);
builder.Services.AddJobsDashboard(builder.Configuration);
builder.Services.AddScoped<CoverImages>();
builder.Services.AddSingleton<PostFiles>();
// CT-080: with several api replicas, hub messages go through the Valkey backplane (Realtime:Redis).
var signalR = builder.Services.AddSignalR();
if (RealtimeBackplane.ConnectionString(builder.Configuration) is { } backplane)
{
    signalR.AddStackExchangeRedis(backplane, options => options.Configuration.ChannelPrefix = RedisChannel.Literal("cone"));
}
builder.Services.AddSingleton<IPostNotifier, HubPostNotifier>();
builder.Services.AddSingleton<IPostFeedSignalHandler, HubFeedSignalHandler>();
builder.Services.AddSingleton<INotificationPush, HubNotificationPush>();
builder.Services.AddHostedService<PostgresFeedListener>();
builder.Services.AddSingleton(new CommunityLimits(builder.Configuration.GetValue("Communities:MaxPerUser", 5)));
builder.Services.AddProblemDetails();

// Per user, not per address: every browser request reaches the Api through the web server (BFF).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(ContentEndpoints.LinkPreviewRateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirst("sub")?.Value ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.AddOpenApi();
builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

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
app.MapCommentEndpoints();
app.MapReactionEndpoints();
app.MapBookmarkEndpoints();
app.MapHomeEndpoints();
app.MapAdminUserEndpoints();
app.MapNotificationEndpoints();
app.MapFileScanEndpoints();
app.MapModerationEndpoints();
app.MapHub<FeedHub>(FeedHubContract.Path);

app.Run();

/// <summary>Exposed for WebApplicationFactory in integration tests.</summary>
public partial class Program
{
}
