using COne.Application.Jobs;
using COne.Application.Posts;
using Hangfire;

namespace COne.Worker;

/// <summary>Registers the recurring jobs (TS-10) once the worker starts; AddOrUpdate keeps one definition per id.</summary>
public sealed partial class RecurringJobsRegistration(IRecurringJobManager recurringJobs, ILogger<RecurringJobsRegistration> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        // 02:00 UTC = 09:00 in Vietnam: outside working hours anywhere it matters.
        recurringJobs.AddOrUpdate<CleanupJobKeysJob>(
            CleanupJobKeysJob.RecurringJobId, job => job.RunAsync(CancellationToken.None), Cron.Daily(2), new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
        // FR-21: scheduled posts go out within a minute of their time.
        recurringJobs.AddOrUpdate<PublishDuePostsJob>(
            PublishDuePostsJob.RecurringJobId, job => job.RunAsync(CancellationToken.None), Cron.Minutely(), new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
        LogRegistered(logger, 2);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Registered {Count} recurring job(s)")]
    private static partial void LogRegistered(ILogger logger, int count);
}
