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
        var now = timeProvider.GetUtcNow();
        var staleClaims = now - NotificationEmailPolicy.ClaimTimeout;
        var users = await emails.ListDigestUsersAsync(staleClaims, QueueBatch, cancellationToken).ConfigureAwait(false);
        foreach (var userId in users)
        {
            jobs.Enqueue<NotificationEmailJob>(job => job.SendDigestAsync(userId, CancellationToken.None));
        }

        // Urgent email whose job was never queued or died while sending. A copy of a job that is merely still waiting
        // in the queue is harmless: whichever runs second finds the delivery claimed or sent.
        var stale = await emails.ListStaleImmediateAsync(now.AddMinutes(-2), staleClaims, QueueBatch, cancellationToken)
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
        var now = timeProvider.GetUtcNow();
        var waiting = await emails.ListToSendAsync(
            userId, immediate: false, NotificationEmailPolicy.MaxAttempts, now - NotificationEmailPolicy.ClaimTimeout, DigestSize, cancellationToken)
            .ConfigureAwait(false);
        if (waiting.Count > 0)
        {
            await SendAsync(userId, waiting, cancellationToken).ConfigureAwait(false);
        }
    }

    // The claim (TryClaimAsync) has the last word; this only avoids work for what is clearly finished.
    private static bool IsWaiting(Notification notification) =>
        notification.Delivery(NotificationChannel.Email) is { } delivery
        && (delivery.Status is DeliveryStatus.Pending or DeliveryStatus.Sending
            || (delivery.Status == DeliveryStatus.Failed && !delivery.IsExhausted(NotificationEmailPolicy.MaxAttempts)));

    private async Task SendAsync(Guid userId, IReadOnlyList<Notification> notifications, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        // Claim first: a second job for the same deliveries (an overlapping digest run, a requeued urgent email) finds
        // them claimed and sends nothing.
        var claimed = new List<Notification>();
        foreach (var notification in notifications)
        {
            if (notification.Delivery(NotificationChannel.Email) is { } delivery
                && await emails.TryClaimAsync(delivery.Id, NotificationEmailPolicy.MaxAttempts, now - NotificationEmailPolicy.ClaimTimeout, now, cancellationToken)
                    .ConfigureAwait(false))
            {
                claimed.Add(notification);
            }
        }

        if (claimed.Count == 0)
        {
            return;
        }

        var recipient = await emails.FindRecipientAsync(userId, cancellationToken).ConfigureAwait(false);
        var optedOut = await emails.ListEmailOptOutsAsync(userId, cancellationToken).ConfigureAwait(false);
        var outdated = await emails.ListOutdatedAsync(userId, claimed, now, cancellationToken).ConfigureAwait(false);
        var toSend = new List<Notification>();
        foreach (var notification in claimed)
        {
            // No email for a deactivated account, a deleted post or a community the person left; none for an
            // unsubscribed type either, except urgent posts (TS-11.4).
            var unsubscribed = NotificationEmailPolicy.CanUnsubscribe(notification.Type) && optedOut.Contains(notification.Type);
            if (recipient is null || !recipient.IsActive || unsubscribed || outdated.Contains(notification.Id))
            {
                notification.Delivery(NotificationChannel.Email)?.MarkSkipped(now);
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

        // The email is out: record it even if the job is being stopped, or a retry would send it again.
        await emails.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
    }
}
