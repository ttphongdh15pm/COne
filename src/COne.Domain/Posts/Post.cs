using COne.Domain.Common;

namespace COne.Domain.Posts;

/// <summary>An announcement in a channel (FR-20..FR-27). Table: posts.</summary>
public sealed class Post : Entity, ISoftDeletable
{
    public const int MaxTitleLength = 200;

    private Post()
    {
    }

    public Guid CommunityId { get; private set; }

    public Guid ChannelId { get; private set; }

    public Guid AuthorId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    /// <summary>Extended Markdown source (TS-8).</summary>
    public string BodyMarkdown { get; private set; } = string.Empty;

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
        string bodyMarkdown,
        Importance importance,
        bool requiresReadConfirmation,
        DateTimeOffset now) => new()
        {
            CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
            ChannelId = Guard.NotEmpty(channelId, nameof(channelId)),
            AuthorId = Guard.NotEmpty(authorId, nameof(authorId)),
            Title = Guard.Text(title, MaxTitleLength, nameof(title)),
            BodyMarkdown = bodyMarkdown ?? string.Empty,
            Importance = importance,

            // FR-26: urgent announcements always require read confirmation.
            RequiresReadConfirmation = requiresReadConfirmation || importance == Importance.Urgent,
            Status = PostStatus.Draft,
            CreatedAt = Guard.Utc(now, nameof(now)),
            UpdatedAt = now,
        };

    public void Publish(DateTimeOffset now)
    {
        Status = PostStatus.Published;
        PublishAt = Guard.Utc(now, nameof(now));
        UpdatedAt = now;
    }

    public void MarkDeleted(DateTimeOffset deletedAt)
    {
        DeletedAt = Guard.Utc(deletedAt, nameof(deletedAt));
        UpdatedAt = deletedAt;
    }
}
