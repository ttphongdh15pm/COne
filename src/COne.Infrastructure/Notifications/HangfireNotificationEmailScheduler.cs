using COne.Application.Jobs;
using COne.Application.Notifications;
using Microsoft.Extensions.Logging;

namespace COne.Infrastructure.Notifications;

/// <summary>
/// Queues urgent email at once (CT-080). If queueing fails, the 15-minute digest run picks the email up again
/// (<see cref="NotificationEmailJob.QueueDigestsAsync"/>), so a failure here is only logged.
/// </summary>
public sealed partial class HangfireNotificationEmailScheduler(IBackgroundJobs jobs, ILogger<HangfireNotificationEmailScheduler> logger)
    : INotificationEmailScheduler
{
    public void SendNow(IReadOnlyList<Guid> notificationIds)
    {
        ArgumentNullException.ThrowIfNull(notificationIds);
        foreach (var id in notificationIds)
        {
            try
            {
                jobs.Enqueue<NotificationEmailJob>(job => job.SendNowAsync(id, CancellationToken.None));
            }
            catch (Exception exception)
            {
                LogEnqueueFailed(logger, id, exception.Message);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not queue the email of notification {NotificationId}: {Reason}")]
    private static partial void LogEnqueueFailed(ILogger logger, Guid notificationId, string reason);
}
