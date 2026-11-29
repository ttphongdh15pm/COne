using COne.Domain.Common;

namespace COne.Domain.Posts;

/// <summary>An announcement in a channel (FR-20..FR-27). Table: posts.</summary>
public sealed class Post : Entity, ISoftDeletable
{
    public const int MaxTitleLength = 200;
    public const int MaxBodyLength = 500_000;
    public const int MaxAttachments = 10;
    public const int MaxCoverImageKeyLength = 512;

    private Post()
    {
    }

    public Guid CommunityId { get; private set; }

    public Guid ChannelId { get; private set; }

    public Guid AuthorId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    /// <summary>Whitelisted HTML (ADR-0006); the application sanitizes it before it gets here.</summary>
    public string BodyHtml { get; private set; } = string.Empty;

    /// <summary>The body without markup, for search and previews.</summary>
    public string BodyText { get; private set; } = string.Empty;

    /// <summary>Storage key of the cover image, or null (FR-20).</summary>
    public string? CoverImageKey { get; private set; }

    /// <summary>Set when the content changes after publishing; shown as "Edited" (CT-030).</summary>
    public DateTimeOffset? EditedAt { get; private set; }

    public Importance Importance { get; private set; }

    public bool RequiresReadConfirmation { get; private set; }

    public bool IsPinned { get; private set; }

    public PostStatus Status { get; private set; }

    public DateTimeOffset? PublishAt { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Post CreateDraft(
        Guid communityId,
        Guid channelId,
        Guid authorId,
        string title,
        string bodyHtml,
        Importance importance,
        bool requiresReadConfirmation,
        DateTimeOffset now,
        string? bodyText = null) => new()
        {
            CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
            ChannelId = Guard.NotEmpty(channelId, nameof(channelId)),
            AuthorId = Guard.NotEmpty(authorId, nameof(authorId)),
            Title = Guard.Text(title, MaxTitleLength, nameof(title)),
            BodyHtml = CheckBody(bodyHtml),
            BodyText = bodyText ?? string.Empty,
            Importance = importance,

            // FR-26: urgent announcements always require read confirmation.
            RequiresReadConfirmation = requiresReadConfirmation || importance == Importance.Urgent,
            Status = PostStatus.Draft,
            CreatedAt = Guard.Utc(now, nameof(now)),
            UpdatedAt = now,
        };

    public bool IsPublished => Status == PostStatus.Published;

    /// <summary>
    /// Changes title and body. Drafts are saved often (auto-save every 10 seconds); after publishing, an edit marks the
    /// post as edited (CT-030).
    /// </summary>
    public void UpdateContent(string title, string bodyHtml, string bodyText, DateTimeOffset now)
    {
        var newTitle = Guard.Text(title, MaxTitleLength, nameof(title));
        var newBody = CheckBody(bodyHtml);
        _ = Guard.Utc(now, nameof(now));
        if (IsPublished && (newTitle != Title || newBody != BodyHtml))
        {
            EditedAt = now;
        }

        Title = newTitle;
        BodyHtml = newBody;
        BodyText = bodyText ?? string.Empty;
        UpdatedAt = now;
    }

    /// <summary>Sets or clears the cover image; returns the previous key so the caller can delete that file.</summary>
    public string? SetCoverImage(string? key, DateTimeOffset now)
    {
        var previous = CoverImageKey;
        CoverImageKey = Guard.OptionalText(key, MaxCoverImageKeyLength, nameof(key));
        if (IsPublished && previous != CoverImageKey)
        {
            EditedAt = Guard.Utc(now, nameof(now));
        }

        UpdatedAt = Guard.Utc(now, nameof(now));
        return previous;
    }

    public void Publish(DateTimeOffset now)
    {
        if (IsPublished)
        {
            throw new InvalidOperationException("The post is already published.");
        }

        Status = PostStatus.Published;
        PublishAt = Guard.Utc(now, nameof(now));
        UpdatedAt = now;
    }

    /// <summary>Attachments or the cover changed after publishing.</summary>
    public void MarkEdited(DateTimeOffset now)
    {
        if (IsPublished)
        {
            EditedAt = Guard.Utc(now, nameof(now));
        }

        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    public void MarkDeleted(DateTimeOffset deletedAt)
    {
        DeletedAt = Guard.Utc(deletedAt, nameof(deletedAt));
        UpdatedAt = deletedAt;
    }

    private static string CheckBody(string? body) =>
        body is { Length: > MaxBodyLength } ? throw new ArgumentException($"Body is longer than {MaxBodyLength} characters.", nameof(body)) : body ?? string.Empty;
}
