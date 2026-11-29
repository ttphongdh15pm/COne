using COne.Application;
using COne.Infrastructure;
using COne.Infrastructure.Jobs;
using COne.Worker;
using Hangfire;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.AddJsonConsole();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddConeJobs(builder.Configuration, prepareSchema: true);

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
