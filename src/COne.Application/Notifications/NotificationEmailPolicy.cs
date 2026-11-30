using COne.Application.Communities;
using COne.Application.Files;
using COne.Application.Moderation;
using COne.Application.Posts;
using COne.Domain.Notifications;

namespace COne.Application.Notifications;

/// <summary>
/// Which notifications also go out by email (CT-080, the user's decision of 2026-11-29): urgent and important posts,
/// @mentions, invitations and read reminders. Normal posts and the other types stay in the app until CT-082 lets people
/// choose. Urgent email is sent at once; the rest waits for the 15-minute digest.
/// </summary>
public static class NotificationEmailPolicy
{
    /// <summary>The first try plus Hangfire's three retries (TS-10); after that the delivery stays failed (dead letter).</summary>
    public const int MaxAttempts = 4;

    public static readonly TimeSpan DigestInterval = TimeSpan.FromMinutes(15);

    /// <summary>A claim older than this belongs to a job that died while sending; another job may take it over.</summary>
    public static readonly TimeSpan ClaimTimeout = TimeSpan.FromMinutes(10);

    private static readonly HashSet<string> EmailTypes = new(StringComparer.Ordinal)
    {
        PostNotificationTypes.Urgent,
        PostNotificationTypes.Important,
        CommentService.MentionNotificationType,
        MemberNotificationTypes.Invited,
        ReadService.ReminderNotificationType,

        // CT-104: virus alerts, to the uploader and the system admins.
        FileScanNotificationTypes.Infected,
        FileScanNotificationTypes.InfectedAdmin,
        FileScanNotificationTypes.ScanFailed,

        // CT-100: a moderator's warning reaches the author by email too.
        ModerationNotificationTypes.Warning,
    };

    public static IReadOnlyCollection<string> Types => EmailTypes;

    public static bool SendsEmail(string type) => EmailTypes.Contains(type);

    /// <summary>
    /// TS-11.4: urgent posts always reach people, so their email has no unsubscribe link. Neither have the admins' security
    /// alerts (CT-104, the user's decision); uploaders may stop the email about their own blocked file. A moderator's
    /// warning always reaches the author (CT-100, the user's decision).
    /// </summary>
    public static bool CanUnsubscribe(string type) =>
        SendsEmail(type) && type is not (PostNotificationTypes.Urgent or FileScanNotificationTypes.InfectedAdmin
            or FileScanNotificationTypes.ScanFailed or ModerationNotificationTypes.Warning);

    /// <summary>Sent on its own, at once; everything else is batched.</summary>
    public static bool IsImmediate(Notification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);
        return notification.Priority == NotificationPriority.High;
    }
}
