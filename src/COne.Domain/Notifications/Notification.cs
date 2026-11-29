using COne.Domain.Common;

namespace COne.Domain.Notifications;

/// <summary>TS-11.4: high priority (urgent posts) is delivered even when the person muted notifications or is in quiet hours.</summary>
public enum NotificationPriority
{
    Normal = 0,
    High = 1,
}

/// <summary>
/// A notification for one user (FR-60, CT-080). Its text comes from the template of its <see cref="Type"/>, filled with
/// <see cref="Title"/> and <see cref="Context"/>, in the reader's language. It owns one delivery per channel.
/// </summary>
public sealed class Notification : Entity
{
    public const int MaxTypeLength = 64;
    public const int MaxTitleLength = 300;
    public const int MaxContextLength = 200;
    public const int MaxTargetTypeLength = 64;

    private readonly List<NotificationDelivery> _deliveries = [];

    private Notification()
    {
    }

    public Guid UserId { get; private set; }

    /// <summary>For example "post.published", "event.reminder", "comment.mention".</summary>
    public string Type { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    /// <summary>A second template value, for example the community a post was published in.</summary>
    public string? Context { get; private set; }

    public NotificationPriority Priority { get; private set; }

    public string? TargetType { get; private set; }

    public Guid? TargetId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public IReadOnlyList<NotificationDelivery> Deliveries => _deliveries;

    public bool BypassesMute => Priority == NotificationPriority.High;

    /// <summary>Every notification is shown in the app, so it starts with a pending in-app delivery.</summary>
    public static Notification Create(
        Guid userId,
        string type,
        string title,
        string? targetType,
        Guid? targetId,
        DateTimeOffset now,
        NotificationPriority priority = NotificationPriority.Normal,
        string? context = null)
    {
        if (!Enum.IsDefined(priority))
        {
            throw new ArgumentOutOfRangeException(nameof(priority));
        }

        var notification = new Notification
        {
            UserId = Guard.NotEmpty(userId, nameof(userId)),
            Type = Guard.Text(type, MaxTypeLength, nameof(type)),
            Title = Truncate(Guard.Text(title, int.MaxValue, nameof(title)), MaxTitleLength),
            Context = string.IsNullOrWhiteSpace(context) ? null : Truncate(context.Trim(), MaxContextLength),
            Priority = priority,
            TargetType = Guard.OptionalText(targetType, MaxTargetTypeLength, nameof(targetType)),
            TargetId = targetId,
            CreatedAt = Guard.Utc(now, nameof(now)),
        };
        notification._deliveries.Add(NotificationDelivery.Create(notification.Id, NotificationChannel.InApp, now));
        return notification;
    }

    /// <summary>Adds a channel (email, CT-080 part 2); a channel is only added once.</summary>
    public NotificationDelivery AddDelivery(NotificationChannel channel, DateTimeOffset now)
    {
        if (!Enum.IsDefined(channel))
        {
            throw new ArgumentOutOfRangeException(nameof(channel));
        }

        var existing = Delivery(channel);
        if (existing is not null)
        {
            return existing;
        }

        var delivery = NotificationDelivery.Create(Id, channel, now);
        _deliveries.Add(delivery);
        return delivery;
    }

    public NotificationDelivery? Delivery(NotificationChannel channel) => _deliveries.Find(d => d.Channel == channel);

    /// <summary>Reading it in the app also marks the in-app delivery opened.</summary>
    public void MarkRead(DateTimeOffset now)
    {
        ReadAt ??= Guard.Utc(now, nameof(now));
        Delivery(NotificationChannel.InApp)?.MarkOpened(now);
    }

    // Titles come from user content (post titles, community names) that may be longer than a notification keeps.
    private static string Truncate(string value, int maxLength) => value.Length > maxLength ? value[..(maxLength - 1)] + "…" : value;
}
