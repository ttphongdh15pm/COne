namespace COne.Application.Notifications;

/// <summary>
/// Delivers saved notifications to people who are online (CT-080). Every notification saved anywhere reaches this port
/// once its row is committed (an EF interceptor calls it), so use cases only write <c>Notification</c> rows.
/// The Api pushes over SignalR; the Worker hands the ids to the Api. Best effort: failures are logged and the
/// notification stays in the person's list (CT-081).
/// </summary>
public interface INotificationPush
{
    Task PushAsync(IReadOnlyList<Guid> notificationIds, CancellationToken cancellationToken);
}

public sealed class NullNotificationPush : INotificationPush
{
    public Task PushAsync(IReadOnlyList<Guid> notificationIds, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>Starts the fan-out of a newly published post in the background (implemented with Hangfire).</summary>
public interface IPostNotificationScheduler
{
    void PostPublished(Guid postId);
}

public sealed class NullPostNotificationScheduler : IPostNotificationScheduler
{
    public void PostPublished(Guid postId)
    {
    }
}
