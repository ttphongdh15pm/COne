using COne.Application.Notifications;
using COne.Contracts.Notifications;
using COne.Contracts.Posts;
using COne.Domain.Notifications;
using COne.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace COne.Api.Realtime;

/// <summary>
/// Sends new notifications to their user's connections (CT-080) and records the in-app delivery: sent once handed to
/// SignalR, failed when that throws. Notifications saved in the Api come here directly; those saved in the Worker arrive
/// through PostgreSQL NOTIFY (<c>PostgresFeedListener</c>).
/// </summary>
public sealed partial class HubNotificationPush(
    IHubContext<FeedHub> hub, IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<HubNotificationPush> logger)
    : INotificationPush
{
    private const int ChunkSize = 500;

    public async Task PushAsync(IReadOnlyList<Guid> notificationIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notificationIds);

        // A context of its own: this runs while the context that saved the notifications finishes its save.
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var chunk in notificationIds.Chunk(ChunkSize))
        {
            var notifications = await context.Notifications.AsNoTracking()
                .Include(n => n.Deliveries)
                // CT-013: nothing reaches the open tabs of a locked user; the rows stay pending in their list.
                .Where(n => chunk.Contains(n.Id) && context.Users.Any(u => u.Id == n.UserId && u.IsActive))
                .ToListAsync(cancellationToken);

            foreach (var notification in notifications)
            {
                var delivery = notification.Delivery(NotificationChannel.InApp);
                if (delivery is null || delivery.Status != DeliveryStatus.Pending)
                {
                    continue;
                }

                try
                {
                    await hub.Clients.Group(FeedHub.UserGroup(notification.UserId))
                        .SendAsync(FeedHubContract.Notification, ToEvent(notification), cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // The hub (or its backplane) is down: the others would wait for the same timeout one by one. They stay
                    // pending and are still in the person's list (CT-081).
                    await MarkAsync(context, delivery.Id, DeliveryStatus.Failed, exception.GetType().Name, cancellationToken);
                    LogSendFailed(logger, notification.Id, exception.Message);
                    return;
                }

                await MarkAsync(context, delivery.Id, DeliveryStatus.Sent, null, cancellationToken);
            }
        }
    }

    // Only a pending delivery changes: one the person opened in the meantime stays opened.
    private Task<int> MarkAsync(AppDbContext context, Guid deliveryId, DeliveryStatus status, string? error, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return context.NotificationDeliveries
            .Where(d => d.Id == deliveryId && d.Status == DeliveryStatus.Pending)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(d => d.Status, status)
                    .SetProperty(d => d.Attempts, d => d.Attempts + 1)
                    .SetProperty(d => d.LastError, error)
                    .SetProperty(d => d.UpdatedAt, now),
                cancellationToken);
    }

    public static NotificationEvent ToEvent(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        return new NotificationEvent(
            notification.Id,
            notification.Type,
            notification.Title,
            notification.Context,
            notification.Priority == NotificationPriority.High ? NotificationPriorities.High : NotificationPriorities.Normal,
            notification.TargetType,
            notification.TargetId,
            notification.CreatedAt);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not push notification {NotificationId}: {Reason}")]
    private static partial void LogSendFailed(ILogger logger, Guid notificationId, string reason);
}
