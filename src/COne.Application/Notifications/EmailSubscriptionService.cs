using COne.Application.Authorization;
using COne.Domain.Notifications;

namespace COne.Application.Notifications;

/// <summary>One email type and whether the person still receives it.</summary>
public sealed record EmailSubscription(string Type, bool Subscribed);

public interface INotificationOptOutRepository
{
    Task<IReadOnlySet<string>> ListTypesAsync(Guid userId, NotificationChannel channel, CancellationToken cancellationToken);

    /// <summary>Stores the opt-out; nothing happens when it already exists (two clicks at once are fine).</summary>
    Task AddAsync(NotificationOptOut optOut, CancellationToken cancellationToken);

    Task RemoveAsync(Guid userId, string type, NotificationChannel channel, CancellationToken cancellationToken);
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

        if (subscribed)
        {
            await optOuts.RemoveAsync(user.UserId, type, NotificationChannel.Email, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await optOuts.AddAsync(NotificationOptOut.Create(user.UserId, type, NotificationChannel.Email, timeProvider.GetUtcNow()), cancellationToken)
                .ConfigureAwait(false);
        }

        return true;
    }
}
