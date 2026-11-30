using System.Globalization;

namespace COne.Localization;

/// <summary>
/// The text of a notification in a language (CT-080), shared by the web, the desktop app and email. One template per
/// notification type: {0} is the notification's title, {1} its context (for example the community name).
/// </summary>
public static class NotificationTexts
{
    private const string GenericKey = "Notification_Generic";

    private static readonly Dictionary<string, string> Keys = new(StringComparer.Ordinal)
    {
        ["post.published"] = "Notification_PostPublished",
        ["post.important"] = "Notification_PostImportant",
        ["post.urgent"] = "Notification_PostUrgent",
        ["post.read.reminder"] = "Notification_PostReadReminder",
        ["comment.mention"] = "Notification_CommentMention",
        ["community.invitation"] = "Notification_CommunityInvitation",
        ["community.invitation.accepted"] = "Notification_CommunityInvitationAccepted",
        ["community.invitation.declined"] = "Notification_CommunityInvitationDeclined",
        ["community.join.requested"] = "Notification_CommunityJoinRequested",
        ["community.join.approved"] = "Notification_CommunityJoinApproved",
        ["community.join.rejected"] = "Notification_CommunityJoinRejected",
        ["community.member.removed"] = "Notification_CommunityMemberRemoved",
        ["file.infected"] = "Notification_FileInfected",
        ["file.infected.admin"] = "Notification_FileInfectedAdmin",
        ["file.scan.failed"] = "Notification_FileScanFailed",
        ["report.resolved.action"] = "Notification_ReportActionTaken",
        ["report.resolved.kept"] = "Notification_ReportKept",
        ["moderation.warning"] = "Notification_ModerationWarning",
    };

    private static readonly Dictionary<string, string> NameKeys = new(StringComparer.Ordinal)
    {
        ["post.urgent"] = "NotificationType_PostUrgent",
        ["post.important"] = "NotificationType_PostImportant",
        ["comment.mention"] = "NotificationType_CommentMention",
        ["community.invitation"] = "NotificationType_CommunityInvitation",
        ["post.read.reminder"] = "NotificationType_PostReadReminder",
        ["file.infected"] = "NotificationType_FileInfected",
        ["file.infected.admin"] = "NotificationType_FileInfectedAdmin",
        ["file.scan.failed"] = "NotificationType_FileScanFailed",
        ["moderation.warning"] = "NotificationType_ModerationWarning",
    };

    /// <summary>Types with a display name: the ones sent by email, which people can stop (CT-080).</summary>
    public static IReadOnlyCollection<string> NamedTypes => NameKeys.Keys;

    /// <summary>The display name of a type, for example on the unsubscribe page; null when the type has none.</summary>
    public static string? TypeName(string type, CultureInfo culture) =>
        type is not null && NameKeys.TryGetValue(type, out var key) ? Translations.Get(key, culture) : null;

    /// <summary>Types with their own template; a test keeps this list in step with the types the server writes.</summary>
    public static IReadOnlyCollection<string> KnownTypes => Keys.Keys;

    /// <summary>The filled template; an unknown type (from a newer server) shows the title alone.</summary>
    public static string Format(string type, string title, string? context, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(title);
        var key = type is not null && Keys.TryGetValue(type, out var known) ? known : GenericKey;
        return string.Format(culture, Translations.Get(key, culture), title, context ?? string.Empty);
    }
}
