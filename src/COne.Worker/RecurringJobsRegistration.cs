using COne.Application.Files;
using COne.Application.Jobs;
using COne.Application.Notifications;
using COne.Application.Posts;
using Hangfire;

namespace COne.Worker;

/// <summary>Registers the recurring jobs (TS-10) once the worker starts; AddOrUpdate keeps one definition per id.</summary>
public sealed partial class RecurringJobsRegistration(
    IRecurringJobManager recurringJobs, IBackgroundJobClient jobs, ILogger<RecurringJobsRegistration> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        // 02:00 UTC = 09:00 in Vietnam: outside working hours anywhere it matters.
        recurringJobs.AddOrUpdate<CleanupJobKeysJob>(
            CleanupJobKeysJob.RecurringJobId, job => job.RunAsync(CancellationToken.None), Cron.Daily(2), new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
        // FR-21: scheduled posts go out within a minute of their time.
        recurringJobs.AddOrUpdate<PublishDuePostsJob>(
            PublishDuePostsJob.RecurringJobId, job => job.RunAsync(CancellationToken.None), Cron.Minutely(), new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        // CT-080: the email digest every 15 minutes; urgent email does not wait for it.
        recurringJobs.AddOrUpdate<NotificationEmailJob>(
            NotificationEmailJob.DigestRecurringJobId, job => job.QueueDigestsAsync(CancellationToken.None), "*/15 * * * *", new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        // CT-104: scans that were never run are queued again. Files from before CT-104 get a scan once per start.
        recurringJobs.AddOrUpdate<FileScanJob>(
            FileScanJob.SweepRecurringJobId, job => job.SweepAsync(CancellationToken.None), "*/5 * * * *", new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
        jobs.Enqueue<FileScanJob>(job => job.BackfillAsync(CancellationToken.None));
        LogRegistered(logger, 4);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Registered {Count} recurring job(s)")]
    private static partial void LogRegistered(ILogger logger, int count);
}
