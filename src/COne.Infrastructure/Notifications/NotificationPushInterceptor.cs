using COne.Application.Notifications;
using COne.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace COne.Infrastructure.Notifications;

/// <summary>
/// The one entry point of the notification pipeline (CT-080): whichever use case saves a <see cref="Notification"/>,
/// its id goes to <see cref="INotificationPush"/> once the row is committed. One instance per DbContext (scoped).
/// Pushing is best effort: a failure is logged and never fails the save that already succeeded.
/// </summary>
public sealed partial class NotificationPushInterceptor(INotificationPush push, ILogger<NotificationPushInterceptor> logger)
    : SaveChangesInterceptor
{
    private List<Guid> _added = [];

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
        var ids = Take();
        if (ids.Count > 0)
        {
            try
            {
                await push.PushAsync(ids, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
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

        _added.AddRange(context.ChangeTracker.Entries<Notification>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity.Id));
    }

    private List<Guid> Take()
    {
        var ids = _added;
        _added = [];
        return ids;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not push {Count} new notifications: {Reason}")]
    private static partial void LogPushFailed(ILogger logger, int count, string reason);
}
