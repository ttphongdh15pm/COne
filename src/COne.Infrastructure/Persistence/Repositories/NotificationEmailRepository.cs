using COne.Application.Notifications;
using COne.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class NotificationEmailRepository(AppDbContext context) : INotificationEmailRepository
{
    private IQueryable<Notification> WithPendingEmail(NotificationPriority priority) =>
        context.Notifications.Where(n => n.Priority == priority
            && n.Deliveries.Any(d => d.Channel == NotificationChannel.Email && d.Status == DeliveryStatus.Pending));

    public Task<Notification?> FindAsync(Guid notificationId, CancellationToken cancellationToken) =>
        context.Notifications.Include(n => n.Deliveries).FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken);

    public async Task<IReadOnlyList<Notification>> ListToSendAsync(
        Guid userId, bool immediate, int maxAttempts, int take, CancellationToken cancellationToken)
    {
        var priority = immediate ? NotificationPriority.High : NotificationPriority.Normal;
        return await context.Notifications
            .Include(n => n.Deliveries)
            .Where(n => n.UserId == userId && n.Priority == priority
                && n.Deliveries.Any(d => d.Channel == NotificationChannel.Email
                    && (d.Status == DeliveryStatus.Pending || (d.Status == DeliveryStatus.Failed && d.Attempts < maxAttempts))))
            .OrderBy(n => n.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ListDigestUsersAsync(int take, CancellationToken cancellationToken) =>
        await WithPendingEmail(NotificationPriority.Normal).Select(n => n.UserId).Distinct().Take(take).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListStaleImmediateAsync(DateTimeOffset createdBefore, int take, CancellationToken cancellationToken) =>
        await WithPendingEmail(NotificationPriority.High)
            .Where(n => n.CreatedAt < createdBefore)
            .OrderBy(n => n.CreatedAt)
            .Select(n => n.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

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
    public Task<NotificationOptOut?> FindAsync(Guid userId, string type, NotificationChannel channel, CancellationToken cancellationToken) =>
        context.NotificationOptOuts.FirstOrDefaultAsync(o => o.UserId == userId && o.Type == type && o.Channel == channel, cancellationToken);

    public async Task<IReadOnlySet<string>> ListTypesAsync(Guid userId, NotificationChannel channel, CancellationToken cancellationToken) =>
        (await context.NotificationOptOuts.AsNoTracking()
            .Where(o => o.UserId == userId && o.Channel == channel)
            .Select(o => o.Type)
            .ToListAsync(cancellationToken))
        .ToHashSet(StringComparer.Ordinal);

    public void Add(NotificationOptOut optOut) => context.NotificationOptOuts.Add(optOut);

    public void Remove(NotificationOptOut optOut) => context.NotificationOptOuts.Remove(optOut);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
