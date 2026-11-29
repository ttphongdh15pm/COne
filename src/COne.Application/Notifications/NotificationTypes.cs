using COne.Domain.Notifications;
using COne.Domain.Posts;

namespace COne.Application.Notifications;

/// <summary>
/// Notification types of new posts (CT-080). Every type has a template in COne.Localization (NotificationTexts);
/// the other types live next to the use case that writes them (MemberNotificationTypes, CommentService, ReadService).
/// </summary>
public static class PostNotificationTypes
{
    public const string Published = "post.published";
    public const string Important = "post.important";
    public const string Urgent = "post.urgent";

    public const string PostTarget = "post";

    /// <summary>A member gets one of these per post, whatever the importance was when the fan-out ran (unique index).</summary>
    public static readonly IReadOnlyList<string> All = [Published, Important, Urgent];

    /// <summary>TS-11.4: urgent posts are high priority, so mute and quiet hours never hold them back.</summary>
    public static (string Type, NotificationPriority Priority) For(Importance importance) => importance switch
    {
        Importance.Urgent => (Urgent, NotificationPriority.High),
        Importance.Important => (Important, NotificationPriority.Normal),
        _ => (Published, NotificationPriority.Normal),
    };
}
