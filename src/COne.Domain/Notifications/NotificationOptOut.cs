using COne.Domain.Common;

namespace COne.Domain.Notifications;

/// <summary>
/// A person stopped one notification type on one channel, for example through the unsubscribe link of an email (CT-080).
/// The notification itself still appears in the app.
/// </summary>
public sealed class NotificationOptOut
{
    private NotificationOptOut()
    {
    }

    public Guid UserId { get; private set; }

    public string Type { get; private set; } = string.Empty;

    public NotificationChannel Channel { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static NotificationOptOut Create(Guid userId, string type, NotificationChannel channel, DateTimeOffset now)
    {
        if (!Enum.IsDefined(channel))
        {
            throw new ArgumentOutOfRangeException(nameof(channel));
        }

        return new NotificationOptOut
        {
            UserId = Guard.NotEmpty(userId, nameof(userId)),
            Type = Guard.Text(type, Notification.MaxTypeLength, nameof(type)),
            Channel = channel,
            CreatedAt = Guard.Utc(now, nameof(now)),
        };
    }
}
