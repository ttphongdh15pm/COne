using COne.Application.Moderation;
using COne.Application.Notifications;
using COne.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class NotificationEmailRepository(AppDbContext context) : INotificationEmailRepository
{
    public Task<Notification?> FindAsync(Guid notificationId, CancellationToken cancellationToken) =>
        context.Notifications.Include(n => n.Deliveries).FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken);

    public async Task<IReadOnlyList<Notification>> ListToSendAsync(
        Guid userId, bool immediate, int maxAttempts, DateTimeOffset staleBefore, int take, CancellationToken cancellationToken)
    {
        var priority = immediate ? NotificationPriority.High : NotificationPriority.Normal;
        return await context.Notifications
            .Include(n => n.Deliveries)
            .Where(n => n.UserId == userId && n.Priority == priority
                && n.Deliveries.Any(d => d.Channel == NotificationChannel.Email
                    && (d.Status == DeliveryStatus.Pending
                        || (d.Status == DeliveryStatus.Failed && d.Attempts < maxAttempts)
                        || (d.Status == DeliveryStatus.Sending && d.UpdatedAt < staleBefore))))
            .OrderBy(n => n.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ListDigestUsersAsync(DateTimeOffset staleBefore, int take, CancellationToken cancellationToken) =>
        await context.Notifications
            .Where(n => n.Priority == NotificationPriority.Normal
                && n.Deliveries.Any(d => d.Channel == NotificationChannel.Email
                    && (d.Status == DeliveryStatus.Pending || (d.Status == DeliveryStatus.Sending && d.UpdatedAt < staleBefore))))
            .Select(n => n.UserId)
            .Distinct()
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListStaleImmediateAsync(
        DateTimeOffset createdBefore, DateTimeOffset staleBefore, int take, CancellationToken cancellationToken) =>
        await context.Notifications
            .Where(n => n.Priority == NotificationPriority.High
                && n.Deliveries.Any(d => d.Channel == NotificationChannel.Email
                    && ((d.Status == DeliveryStatus.Pending && d.CreatedAt < createdBefore)
                        || (d.Status == DeliveryStatus.Sending && d.UpdatedAt < staleBefore))))
            .OrderBy(n => n.CreatedAt)
            .Select(n => n.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<bool> TryClaimAsync(
        Guid deliveryId, int maxAttempts, DateTimeOffset staleBefore, DateTimeOffset now, CancellationToken cancellationToken) =>
        await context.NotificationDeliveries
            .Where(d => d.Id == deliveryId
                && (d.Status == DeliveryStatus.Pending
                    || (d.Status == DeliveryStatus.Failed && d.Attempts < maxAttempts)
                    || (d.Status == DeliveryStatus.Sending && d.UpdatedAt < staleBefore)))
            .ExecuteUpdateAsync(set => set.SetProperty(d => d.Status, DeliveryStatus.Sending).SetProperty(d => d.UpdatedAt, now), cancellationToken)
        == 1;

    public async Task<IReadOnlySet<Guid>> ListOutdatedAsync(
        Guid userId, IReadOnlyList<Notification> notifications, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notifications);
        var byPost = notifications
            // A moderator's warning still reaches the author when the post itself was deleted (CT-100).
            .Where(n => n.TargetType == PostNotificationTypes.PostTarget && n.TargetId is not null && n.Type != ModerationNotificationTypes.Warning)
            .ToLookup(n => n.TargetId.GetValueOrDefault());
        if (byPost.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var postIds = byPost.Select(g => g.Key).ToList();

        // Posts still visible to this user: not deleted, in a community they are still an active member of.
        var current = await (from post in context.Posts.AsNoTracking()
                             join membership in context.Memberships.AsNoTracking() on post.CommunityId equals membership.CommunityId
                             where postIds.Contains(post.Id) && membership.UserId == userId
                                   && (post.HiddenAt == null || post.AuthorId == userId)
                                   && (membership.ExpiresAt == null || membership.ExpiresAt > now)
                             select post.Id)
            .ToListAsync(cancellationToken);

        return byPost.Where(g => !current.Contains(g.Key)).SelectMany(g => g).Select(n => n.Id).ToHashSet();
    }

    public Task<EmailRecipient?> FindRecipientAsync(Guid userId, CancellationToken cancellationToken) =>
        context.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new EmailRecipient(u.Id, u.Email, u.DisplayName, u.Locale, u.IsActive))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlySet<string>> ListEmailOptOutsAsync(Guid userId, CancellationToken cancellationToken) =>
        (await context.NotificationOptOuts.AsNoTracking()
            .Where(o => o.UserId == userId && o.Channel == NotificationChannel.Email)
            .Select(o => o.Type)
            .ToListAsync(cancellationToken))
        .ToHashSet(StringComparer.Ordinal);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}

public sealed class NotificationOptOutRepository(AppDbContext context) : INotificationOptOutRepository
{
    public async Task<IReadOnlySet<string>> ListTypesAsync(Guid userId, NotificationChannel channel, CancellationToken cancellationToken) =>
        (await context.NotificationOptOuts.AsNoTracking()
            .Where(o => o.UserId == userId && o.Channel == channel)
            .Select(o => o.Type)
            .ToListAsync(cancellationToken))
        .ToHashSet(StringComparer.Ordinal);

    public Task AddAsync(NotificationOptOut optOut, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(optOut);
        var channel = optOut.Channel.ToString();
        return context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO notification_opt_outs (user_id, type, channel, created_at)
            VALUES ({optOut.UserId}, {optOut.Type}, {channel}, {optOut.CreatedAt})
            ON CONFLICT DO NOTHING
            """,
            cancellationToken);
    }

    public Task RemoveAsync(Guid userId, string type, NotificationChannel channel, CancellationToken cancellationToken) =>
        context.NotificationOptOuts
            .Where(o => o.UserId == userId && o.Type == type && o.Channel == channel)
            .ExecuteDeleteAsync(cancellationToken);
}
