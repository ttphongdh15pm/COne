using COne.Application;
using COne.Application.Notifications;
using COne.Application.Posts;
using COne.Infrastructure;
using COne.Infrastructure.Jobs;
using COne.Infrastructure.Realtime;
using COne.Worker;
using Hangfire;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.AddJsonConsole();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddConeJobs(builder.Configuration, prepareSchema: true);

// Scheduled posts published here reach web clients through the Api (PostgreSQL NOTIFY, CT-031).
builder.Services.AddScoped<IPostNotifier, PostgresFeedNotifier>();

// Notifications saved here (the post fan-out, CT-080) are pushed by the Api, which hears about them the same way.
builder.Services.AddSingleton<INotificationPush, PostgresNotificationPush>();

// The Hangfire server (CT-006). Run as many worker containers as needed: each job is taken by one of them.
builder.Services.AddHangfireServer(options =>
{
    var defaults = JobsSetup.ServerOptions($"{Environment.MachineName}:{Environment.ProcessId}");
    options.ServerName = defaults.ServerName;
    options.SchedulePollingInterval = defaults.SchedulePollingInterval;
    options.Queues = defaults.Queues;
});
builder.Services.AddHostedService<RecurringJobsRegistration>();

builder.Build().Run();
