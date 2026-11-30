using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using COne.Application.Communities;
using COne.Application.Files;
using COne.Application.Notifications;
using COne.Domain.Notifications;
using COne.Infrastructure.Persistence;
using COne.Localization;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Email;

/// <summary>
/// Writes notification email in the recipient's language (CT-080), with the shared texts of <see cref="NotificationTexts"/>.
/// Titles come from user content, so every value is HTML-encoded. Links open the web app at <see cref="EmailOptions.SiteUrl"/>.
/// </summary>
public sealed class NotificationEmailComposer(AppDbContext context, EmailOptions options) : INotificationEmailComposer
{
    // Keeps Vietnamese letters readable in the source of the email; markup characters are still encoded.
    private static readonly HtmlEncoder Html = HtmlEncoder.Create(UnicodeRanges.All);

    public async Task<EmailMessage> ComposeAsync(EmailRecipient recipient, IReadOnlyList<Notification> notifications, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        ArgumentNullException.ThrowIfNull(notifications);
        if (notifications.Count == 0)
        {
            throw new ArgumentException("An email needs at least one notification.", nameof(notifications));
        }

        var culture = Languages.Resolve(recipient.Locale);
        var links = await LinksAsync(notifications, cancellationToken);
        var items = notifications
            .Select(n => (Text: NotificationTexts.Format(n.Type, n.Title, n.Context, culture), Link: links[n.Id]))
            .ToList();

        var subject = notifications.Count == 1
            ? items[0].Text
            : string.Format(culture, T("Email_DigestSubject", culture), notifications.Count);
        var stoppable = notifications.Select(n => n.Type).Distinct().Where(NotificationEmailPolicy.CanUnsubscribe).ToList();
        var hasUrgent = notifications.Any(n => n.Type == PostNotificationTypes.Urgent);
        var hasSecurity = notifications.Any(n => n.Type is FileScanNotificationTypes.InfectedAdmin or FileScanNotificationTypes.ScanFailed);

        var html = new StringBuilder();
        var text = new StringBuilder();
        var greeting = string.Format(culture, T("Email_Greeting", culture), recipient.DisplayName);
        html.Append(CultureInfo.InvariantCulture, $"<p>{Encode(greeting)}</p>");
        text.AppendLine(greeting).AppendLine();
        if (notifications.Count > 1)
        {
            html.Append(CultureInfo.InvariantCulture, $"<p>{Encode(T("Email_DigestIntro", culture))}</p>");
            text.AppendLine(T("Email_DigestIntro", culture)).AppendLine();
        }

        html.Append("<ul>");
        foreach (var (itemText, link) in items)
        {
            html.Append(CultureInfo.InvariantCulture, $"<li><a href=\"{Encode(link.AbsoluteUri)}\">{Encode(itemText)}</a></li>");
            text.AppendLine(CultureInfo.InvariantCulture, $"- {itemText}").AppendLine(CultureInfo.InvariantCulture, $"  {link.AbsoluteUri}");
        }

        html.Append("</ul>");
        if (notifications.Count == 1)
        {
            html.Append(CultureInfo.InvariantCulture, $"<p><a href=\"{Encode(items[0].Link.AbsoluteUri)}\">{Encode(T("Email_Open", culture))}</a></p>");
        }

        html.Append("<hr><p style=\"color:#666;font-size:12px\">");
        text.AppendLine().AppendLine("--");
        html.Append(Encode(T("Email_Footer", culture)));
        text.AppendLine(T("Email_Footer", culture));
        foreach (var type in stoppable)
        {
            var label = string.Format(culture, T("Email_Unsubscribe", culture), NotificationTexts.TypeName(type, culture) ?? type);
            var url = UnsubscribeUrl(type);
            html.Append(CultureInfo.InvariantCulture, $"<br><a href=\"{Encode(url.AbsoluteUri)}\">{Encode(label)}</a>");
            text.AppendLine(CultureInfo.InvariantCulture, $"{label}: {url.AbsoluteUri}");
        }

        if (hasUrgent)
        {
            html.Append(CultureInfo.InvariantCulture, $"<br>{Encode(T("Email_UrgentAlwaysSent", culture))}");
            text.AppendLine(T("Email_UrgentAlwaysSent", culture));
        }

        if (hasSecurity)
        {
            html.Append(CultureInfo.InvariantCulture, $"<br>{Encode(T("Email_SecurityAlwaysSent", culture))}");
            text.AppendLine(T("Email_SecurityAlwaysSent", culture));
        }

        html.Append("</p>");
        return new EmailMessage(
            recipient.Email,
            recipient.DisplayName,
            subject,
            html.ToString(),
            text.ToString(),
            stoppable.Count == 1 ? UnsubscribeUrl(stoppable[0]) : null);
    }

    /// <summary>The web page that stops one type (it asks for confirmation, so a link scanner cannot unsubscribe anyone).</summary>
    public Uri UnsubscribeUrl(string type) => Site($"notifications/email?type={Uri.EscapeDataString(type)}");

    private static string T(string key, CultureInfo culture) => Translations.Get(key, culture);

    private static string Encode(string value) => Html.Encode(value);

    private Uri Site(string relative)
    {
        var root = options.SiteUrl.AbsoluteUri.EndsWith('/') ? options.SiteUrl : new Uri(options.SiteUrl.AbsoluteUri + "/");
        return new Uri(root, relative);
    }

    private async Task<Dictionary<Guid, Uri>> LinksAsync(IReadOnlyList<Notification> notifications, CancellationToken cancellationToken)
    {
        var postIds = notifications
            .Where(n => n.TargetType == PostNotificationTypes.PostTarget && n.TargetId is not null)
            .Select(n => n.TargetId.GetValueOrDefault())
            .Distinct()
            .ToList();

        // Deleted posts too: the link then shows the web app's not-found page instead of breaking the email.
        var communities = postIds.Count == 0
            ? new Dictionary<Guid, Guid>()
            : await context.Posts.IgnoreQueryFilters().AsNoTracking()
                .Where(p => postIds.Contains(p.Id))
                .Select(p => new { p.Id, p.CommunityId })
                .ToDictionaryAsync(p => p.Id, p => p.CommunityId, cancellationToken);

        return notifications.ToDictionary(n => n.Id, n => n switch
        {
            { TargetType: PostNotificationTypes.PostTarget, TargetId: { } postId } when communities.TryGetValue(postId, out var communityId) =>
                Site($"communities/{communityId}/posts/{postId}"),
            { TargetType: MemberNotificationTypes.CommunityTarget, TargetId: { } communityId } => Site($"communities/{communityId}"),
            { TargetType: MemberNotificationTypes.InvitationTarget } => Site("communities"),
            _ => Site(string.Empty),
        });
    }
}
