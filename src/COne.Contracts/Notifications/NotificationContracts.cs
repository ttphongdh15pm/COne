namespace COne.Contracts.Notifications;

public static class NotificationPriorities
{
    public const string Normal = "Normal";

    /// <summary>Urgent posts (TS-11.4): show even when notifications are muted or in quiet hours.</summary>
    public const string High = "High";
}

/// <summary>
/// A new notification for the connected user, sent on the feed hub as <c>FeedHubContract.Notification</c> (CT-080).
/// Clients render the text in their own language from <see cref="Type"/>, <see cref="Title"/> and <see cref="Context"/>
/// with <c>COne.Localization.NotificationTexts</c>.
/// </summary>
public sealed record NotificationEvent(
    Guid Id,
    string Type,
    string Title,
    string? Context,
    string Priority,
    string? TargetType,
    Guid? TargetId,
    DateTimeOffset CreatedAt);
