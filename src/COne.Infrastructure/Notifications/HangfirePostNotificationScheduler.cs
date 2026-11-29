using COne.Application.Jobs;
using COne.Application.Notifications;
using Microsoft.Extensions.Logging;

namespace COne.Infrastructure.Notifications;

/// <summary>Queues the fan-out of a published post (CT-080). The post is already published, so a failure is only logged.</summary>
public sealed partial class HangfirePostNotificationScheduler(IBackgroundJobs jobs, ILogger<HangfirePostNotificationScheduler> logger)
    : IPostNotificationScheduler
{
    public void PostPublished(Guid postId)
    {
        try
        {
            jobs.Enqueue<PostNotificationJob>(job => job.RunAsync(postId, CancellationToken.None));
        }
        catch (Exception exception)
        {
            LogEnqueueFailed(logger, postId, exception.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not queue the notifications of post {PostId}: {Reason}")]
    private static partial void LogEnqueueFailed(ILogger logger, Guid postId, string reason);
}
