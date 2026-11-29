using COne.Domain.Notifications;

namespace COne.Application.Notifications;

/// <summary>A composed email. <see cref="UnsubscribeUrl"/> also becomes the List-Unsubscribe header.</summary>
public sealed record EmailMessage(string To, string ToName, string Subject, string HtmlBody, string TextBody, Uri? UnsubscribeUrl);

/// <summary>Sends email through the internal SMTP server (Mailpit in development). Throws when the server refuses it.</summary>
public interface IEmailSender
{
    /// <summary>False when no SMTP server is configured; nothing is then queued for email.</summary>
    bool IsEnabled { get; }

    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public sealed record EmailRecipient(Guid UserId, string Email, string DisplayName, string Locale, bool IsActive);

/// <summary>Writes the email in the recipient's language: one notification, or a digest of several.</summary>
public interface INotificationEmailComposer
{
    Task<EmailMessage> ComposeAsync(EmailRecipient recipient, IReadOnlyList<Notification> notifications, CancellationToken cancellationToken);
}

/// <summary>Queues the immediate (urgent) emails of newly saved notifications (implemented with Hangfire).</summary>
public interface INotificationEmailScheduler
{
    void SendNow(IReadOnlyList<Guid> notificationIds);
}

public sealed class NullNotificationEmailScheduler : INotificationEmailScheduler
{
    public void SendNow(IReadOnlyList<Guid> notificationIds)
    {
    }
}

/// <summary>Port implemented in Infrastructure. Notifications are returned tracked, with their deliveries.</summary>
public interface INotificationEmailRepository
{
    Task<Notification?> FindAsync(Guid notificationId, CancellationToken cancellationToken);

    /// <summary>
    /// The user's email deliveries waiting to go out (pending, failed with fewer than <paramref name="maxAttempts"/>
    /// attempts, or with a stale claim), oldest first: immediate (high priority) ones or digest ones. Not claimed yet.
    /// </summary>
    Task<IReadOnlyList<Notification>> ListToSendAsync(
        Guid userId, bool immediate, int maxAttempts, DateTimeOffset staleBefore, int take, CancellationToken cancellationToken);

    /// <summary>Users with digest emails still pending, or claimed before <paramref name="staleBefore"/>.</summary>
    Task<IReadOnlyList<Guid>> ListDigestUsersAsync(DateTimeOffset staleBefore, int take, CancellationToken cancellationToken);

    /// <summary>
    /// Immediate emails still pending since before <paramref name="createdBefore"/> (for example because queueing failed),
    /// or claimed before <paramref name="staleBefore"/> by a job that died.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListStaleImmediateAsync(
        DateTimeOffset createdBefore, DateTimeOffset staleBefore, int take, CancellationToken cancellationToken);

    /// <summary>
    /// Atomically marks the delivery <c>Sending</c> when it is pending, failed with fewer than <paramref name="maxAttempts"/>
    /// attempts, or claimed before <paramref name="staleBefore"/>. False when another job has it: then it must not be sent.
    /// </summary>
    Task<bool> TryClaimAsync(Guid deliveryId, int maxAttempts, DateTimeOffset staleBefore, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// Of these notifications, the ones that must no longer be emailed: their post was deleted, or the user is no longer
    /// an active member of the post's community.
    /// </summary>
    Task<IReadOnlySet<Guid>> ListOutdatedAsync(
        Guid userId, IReadOnlyList<Notification> notifications, DateTimeOffset now, CancellationToken cancellationToken);

    Task<EmailRecipient?> FindRecipientAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> ListEmailOptOutsAsync(Guid userId, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
