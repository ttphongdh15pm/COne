using COne.Application.Authorization;
using COne.Domain.Notifications;

namespace COne.Application.Notifications;

/// <summary>One email type and whether the person still receives it.</summary>
public sealed record EmailSubscription(string Type, bool Subscribed);

public interface INotificationOptOutRepository
{
    Task<NotificationOptOut?> FindAsync(Guid userId, string type, NotificationChannel channel, CancellationToken cancellationToken);

    Task<IReadOnlySet<string>> ListTypesAsync(Guid userId, NotificationChannel channel, CancellationToken cancellationToken);

    void Add(NotificationOptOut optOut);

    void Remove(NotificationOptOut optOut);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The unsubscribe link of each email type (CT-080). Only the person's own settings; the in-app notification stays.
/// Urgent posts cannot be unsubscribed (TS-11.4). CT-082 builds the full settings page on top of this.
/// </summary>
public sealed class EmailSubscriptionService(INotificationOptOutRepository optOuts, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<EmailSubscription>> ListAsync(CurrentUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var stopped = await optOuts.ListTypesAsync(user.UserId, NotificationChannel.Email, cancellationToken).ConfigureAwait(false);
        return [.. NotificationEmailPolicy.Types
            .Where(NotificationEmailPolicy.CanUnsubscribe)
            .Order(StringComparer.Ordinal)
            .Select(type => new EmailSubscription(type, !stopped.Contains(type)))];
    }

    /// <returns>False when the type has no email that can be stopped.</returns>
    public async Task<bool> SetAsync(CurrentUser user, string type, bool subscribed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (string.IsNullOrEmpty(type) || !NotificationEmailPolicy.CanUnsubscribe(type))
        {
            return false;
        }

        var existing = await optOuts.FindAsync(user.UserId, type, NotificationChannel.Email, cancellationToken).ConfigureAwait(false);
        if (!subscribed && existing is null)
        {
            optOuts.Add(NotificationOptOut.Create(user.UserId, type, NotificationChannel.Email, timeProvider.GetUtcNow()));
        }
        else if (subscribed && existing is not null)
        {
            optOuts.Remove(existing);
        }

        await optOuts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }
}
