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
            var notifications = await context.Notifications
                .Include(n => n.Deliveries)
                .Where(n => chunk.Contains(n.Id))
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
                    delivery.MarkSent(timeProvider.GetUtcNow());
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    delivery.MarkFailed(exception.GetType().Name, timeProvider.GetUtcNow());
                    LogSendFailed(logger, notification.Id, exception.Message);
                }
            }

            await context.SaveChangesAsync(cancellationToken);
            context.ChangeTracker.Clear();
        }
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
