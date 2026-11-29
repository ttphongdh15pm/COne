using COne.Application.Jobs;
using COne.Domain.Notifications;

namespace COne.Application.Notifications;

/// <summary>
/// Email delivery of notifications (CT-080 part 2). Runs in the Worker. A failed send marks the deliveries failed and
/// throws, so Hangfire retries the job (TS-10: after 1, 5 and 15 minutes); after <see cref="NotificationEmailPolicy.MaxAttempts"/>
/// tries the deliveries stay failed and Hangfire's failed list (with its alert) is the dead letter.
/// </summary>
public sealed class NotificationEmailJob(
    INotificationEmailRepository emails,
    INotificationEmailComposer composer,
    IEmailSender sender,
    IBackgroundJobs jobs,
    TimeProvider timeProvider)
{
    public const string DigestRecurringJobId = "notification-email-digest";

    /// <summary>At most this many notifications in one digest; the rest goes in the next one.</summary>
    public const int DigestSize = 50;

    private const int QueueBatch = 1000;

    /// <summary>An immediate email (urgent post) on its own.</summary>
    public async Task SendNowAsync(Guid notificationId, CancellationToken cancellationToken)
    {
        var notification = await emails.FindAsync(notificationId, cancellationToken).ConfigureAwait(false);
        if (notification is null || !IsWaiting(notification))
        {
            return;
        }

        await SendAsync(notification.UserId, [notification], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Every 15 minutes: one digest job per user with waiting emails, and a second chance for stuck urgent ones.</summary>
    /// <returns>How many jobs were queued.</returns>
    public async Task<int> QueueDigestsAsync(CancellationToken cancellationToken)
    {
        var users = await emails.ListDigestUsersAsync(QueueBatch, cancellationToken).ConfigureAwait(false);
        foreach (var userId in users)
        {
            jobs.Enqueue<NotificationEmailJob>(job => job.SendDigestAsync(userId, CancellationToken.None));
        }

        var stale = await emails.ListStaleImmediateAsync(timeProvider.GetUtcNow().AddMinutes(-2), QueueBatch, cancellationToken)
            .ConfigureAwait(false);
        foreach (var notificationId in stale)
        {
            jobs.Enqueue<NotificationEmailJob>(job => job.SendNowAsync(notificationId, CancellationToken.None));
        }

        return users.Count + stale.Count;
    }

    /// <summary>One email listing the user's waiting notifications.</summary>
    public async Task SendDigestAsync(Guid userId, CancellationToken cancellationToken)
    {
        var waiting = await emails.ListToSendAsync(userId, immediate: false, NotificationEmailPolicy.MaxAttempts, DigestSize, cancellationToken)
            .ConfigureAwait(false);
        if (waiting.Count > 0)
        {
            await SendAsync(userId, waiting, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool IsWaiting(Notification notification) =>
        notification.Delivery(NotificationChannel.Email) is { } delivery
        && (delivery.Status == DeliveryStatus.Pending
            || (delivery.Status == DeliveryStatus.Failed && !delivery.IsExhausted(NotificationEmailPolicy.MaxAttempts)));

    private async Task SendAsync(Guid userId, IReadOnlyList<Notification> notifications, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var recipient = await emails.FindRecipientAsync(userId, cancellationToken).ConfigureAwait(false);
        var optedOut = await emails.ListEmailOptOutsAsync(userId, cancellationToken).ConfigureAwait(false);
        var toSend = new List<Notification>();
        foreach (var notification in notifications)
        {
            var delivery = notification.Delivery(NotificationChannel.Email);
            if (delivery is null)
            {
                continue;
            }

            // A deactivated account gets no email; an unsubscribed type neither, except urgent posts (TS-11.4).
            var unsubscribed = NotificationEmailPolicy.CanUnsubscribe(notification.Type) && optedOut.Contains(notification.Type);
            if (recipient is null || !recipient.IsActive || unsubscribed)
            {
                delivery.MarkSkipped(now);
            }
            else
            {
                toSend.Add(notification);
            }
        }

        if (recipient is null || toSend.Count == 0)
        {
            await emails.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        var message = await composer.ComposeAsync(recipient, toSend, cancellationToken).ConfigureAwait(false);
        try
        {
            await sender.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            foreach (var notification in toSend)
            {
                notification.Delivery(NotificationChannel.Email)?.MarkFailed(exception.GetType().Name, timeProvider.GetUtcNow());
            }

            await emails.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        foreach (var notification in toSend)
        {
            notification.Delivery(NotificationChannel.Email)?.MarkSent(timeProvider.GetUtcNow());
        }

        await emails.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
