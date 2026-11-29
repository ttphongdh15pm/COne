using COne.Domain.Common;

namespace COne.Domain.Notifications;

/// <summary>How a notification reaches a person (CT-080). Email arrives with part 2.</summary>
public enum NotificationChannel
{
    InApp = 0,
    Email = 1,
}

/// <summary>NFR-03: the delivery status kept per person and channel.</summary>
public enum DeliveryStatus
{
    Pending = 0,
    Sent = 1,
    Failed = 2,
    Opened = 3,

    /// <summary>Not sent on purpose: the person unsubscribed, left, or the post was deleted.</summary>
    Skipped = 4,

    /// <summary>Claimed by one email job, so a second job never sends it too (CT-080).</summary>
    Sending = 5,
}

/// <summary>One notification on one channel for its recipient (CT-080). Created and owned by <see cref="Notification"/>.</summary>
public sealed class NotificationDelivery : Entity
{
    public const int MaxErrorLength = 500;

    private NotificationDelivery()
    {
    }

    public Guid NotificationId { get; private set; }

    public NotificationChannel Channel { get; private set; }

    public DeliveryStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    internal static NotificationDelivery Create(Guid notificationId, NotificationChannel channel, DateTimeOffset now) => new()
    {
        NotificationId = notificationId,
        Channel = channel,
        Status = DeliveryStatus.Pending,
        CreatedAt = Guard.Utc(now, nameof(now)),
        UpdatedAt = now,
    };

    /// <summary>Handed to the channel. An opened delivery stays opened.</summary>
    public void MarkSent(DateTimeOffset now)
    {
        Attempts++;
        UpdatedAt = Guard.Utc(now, nameof(now));
        LastError = null;
        if (Status != DeliveryStatus.Opened)
        {
            Status = DeliveryStatus.Sent;
        }
    }

    /// <summary>The channel refused it; the error is kept short and never holds message content.</summary>
    public void MarkFailed(string error, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        Attempts++;
        UpdatedAt = Guard.Utc(now, nameof(now));
        LastError = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
        if (Status != DeliveryStatus.Opened)
        {
            Status = DeliveryStatus.Failed;
        }
    }

    /// <summary>The send attempts so far reached the limit: the delivery is left failed (dead letter).</summary>
    public bool IsExhausted(int maxAttempts) => Status == DeliveryStatus.Failed && Attempts >= maxAttempts;

    public void MarkSkipped(DateTimeOffset now)
    {
        if (Status is DeliveryStatus.Pending or DeliveryStatus.Failed or DeliveryStatus.Sending)
        {
            UpdatedAt = Guard.Utc(now, nameof(now));
            Status = DeliveryStatus.Skipped;
        }
    }

    public void MarkOpened(DateTimeOffset now)
    {
        UpdatedAt = Guard.Utc(now, nameof(now));
        Status = DeliveryStatus.Opened;
    }
}
