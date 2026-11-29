using COne.Application.Notifications;
using COne.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace COne.Infrastructure.Notifications;

/// <summary>
/// The one entry point of the notification pipeline (CT-080): whichever use case saves a <see cref="Notification"/>,
/// it gets its email delivery here when <see cref="NotificationEmailPolicy"/> says so, and once the row is committed its
/// id goes to <see cref="INotificationPush"/> (and urgent email to <see cref="INotificationEmailScheduler"/>).
/// One instance per DbContext (scoped). Best effort after the save: a failure is logged and never fails the save.
/// </summary>
public sealed partial class NotificationPushInterceptor(
    INotificationPush push,
    IEmailSender email,
    INotificationEmailScheduler emailScheduler,
    TimeProvider timeProvider,
    ILogger<NotificationPushInterceptor> logger)
    : SaveChangesInterceptor
{
    private List<Guid> _added = [];
    private List<Guid> _immediateEmail = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        var urgent = _immediateEmail;
        var ids = Take();
        if (urgent.Count > 0)
        {
            try
            {
                emailScheduler.SendNow(urgent);
            }
            catch (Exception exception)
            {
                LogEmailQueueFailed(logger, urgent.Count, exception.Message);
            }
        }

        if (ids.Count > 0)
        {
            // The save is committed: neither a cancelled request nor a push failure may make it look failed.
            try
            {
                await push.PushAsync(ids, CancellationToken.None);
            }
            catch (Exception exception)
            {
                LogPushFailed(logger, ids.Count, exception.Message);
            }
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    // Every save in this code base is async; a synchronous save keeps the notifications for the list only (CT-081).
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Take();
        return base.SavedChanges(eventData, result);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Take();
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        Take();
        base.SaveChangesFailed(eventData);
    }

    private void Collect(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var added = context.ChangeTracker.Entries<Notification>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity)
            .ToList();
        foreach (var notification in added)
        {
            _added.Add(notification.Id);
            if (!email.IsEnabled || !NotificationEmailPolicy.SendsEmail(notification.Type))
            {
                continue;
            }

            var delivery = notification.AddDelivery(NotificationChannel.Email, timeProvider.GetUtcNow());
            if (context.Entry(delivery).State == EntityState.Detached)
            {
                context.Add(delivery);
            }

            if (NotificationEmailPolicy.IsImmediate(notification))
            {
                _immediateEmail.Add(notification.Id);
            }
        }
    }

    private List<Guid> Take()
    {
        var ids = _added;
        _added = [];
        _immediateEmail = [];
        return ids;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not push {Count} new notifications: {Reason}")]
    private static partial void LogPushFailed(ILogger logger, int count, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not queue {Count} urgent emails; the digest run retries them: {Reason}")]
    private static partial void LogEmailQueueFailed(ILogger logger, int count, string reason);
}
