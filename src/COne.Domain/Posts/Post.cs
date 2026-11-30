using COne.Domain.Common;

namespace COne.Domain.Posts;

/// <summary>An announcement in a channel (FR-20..FR-27). Table: posts.</summary>
public sealed class Post : Entity, ISoftDeletable
{
    public const int MaxTitleLength = 200;
    public const int MaxBodyLength = 500_000;
    public const int MaxAttachments = 10;
    public const int MaxCoverImageKeyLength = 512;

    /// <summary>FR-23: reminders to confirm are sent at most once a day.</summary>
    public static readonly TimeSpan ReminderInterval = TimeSpan.FromHours(24);

    /// <summary>FR-21: at most three pinned posts per channel.</summary>
    public const int MaxPinnedPerChannel = 3;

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

    /// <summary>FR-50: the author turned comments off; existing comments stay visible.</summary>
    public bool CommentsDisabled { get; private set; }

    public PostStatus Status { get; private set; }

    public DateTimeOffset? PublishAt { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    /// <summary>When readers were last reminded to confirm (FR-23).</summary>
    public DateTimeOffset? ReadReminderSentAt { get; private set; }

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
            Importance = CheckImportance(importance),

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

    /// <summary>FR-21: a draft (or a scheduled post, to move it) goes out by itself at <paramref name="publishAt"/>.</summary>
    public void Schedule(DateTimeOffset publishAt, DateTimeOffset now)
    {
        if (IsPublished)
        {
            throw new InvalidOperationException("The post is already published.");
        }

        if (Guard.Utc(publishAt, nameof(publishAt)) <= Guard.Utc(now, nameof(now)))
        {
            throw new ArgumentException("The publishing time must be in the future.", nameof(publishAt));
        }

        if (ExpiresAt is { } expiry && expiry <= publishAt)
        {
            throw new ArgumentException("The post would expire before it is published.", nameof(publishAt));
        }

        Status = PostStatus.Scheduled;
        PublishAt = publishAt;
        UpdatedAt = now;
    }

    /// <summary>Cancels the schedule; the post becomes a draft again.</summary>
    public void Unschedule(DateTimeOffset now)
    {
        if (Status != PostStatus.Scheduled)
        {
            throw new InvalidOperationException("The post is not scheduled.");
        }

        Status = PostStatus.Draft;
        PublishAt = null;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    public bool IsDueAt(DateTimeOffset now) => Status == PostStatus.Scheduled && PublishAt <= now;

    /// <summary>Called by the scheduler; the post keeps its planned time as publishing time.</summary>
    public void PublishScheduled(DateTimeOffset now)
    {
        if (!IsDueAt(now))
        {
            throw new InvalidOperationException("The post is not due.");
        }

        Status = PostStatus.Published;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    /// <summary>FR-21: after this time the post leaves the feed but stays in the archive. Null keeps it forever.</summary>
    public void SetExpiry(DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        _ = Guard.Utc(now, nameof(now));
        if (expiresAt is { } at)
        {
            if (Guard.Utc(at, nameof(expiresAt)) <= now)
            {
                throw new ArgumentException("The expiry must be in the future.", nameof(expiresAt));
            }

            if (Status == PostStatus.Scheduled && PublishAt is { } publishAt && at <= publishAt)
            {
                throw new ArgumentException("The post would expire before it is published.", nameof(expiresAt));
            }
        }

        ExpiresAt = expiresAt;
        UpdatedAt = now;
    }

    public bool IsExpiredAt(DateTimeOffset now) => ExpiresAt is { } at && at <= now;

    /// <summary>FR-21: pinned posts stay at the top of the feed. The caller checks the per-channel limit.</summary>
    public void Pin(DateTimeOffset now)
    {
        if (!IsPublished)
        {
            throw new InvalidOperationException("Only published posts can be pinned.");
        }

        IsPinned = true;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    public void Unpin(DateTimeOffset now)
    {
        IsPinned = false;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    /// <summary>FR-23: ask readers to confirm. Urgent posts always ask (FR-26).</summary>
    /// <summary>FR-26: marking a post urgent also turns on read confirmation; lowering it later keeps confirmation on.</summary>
    public void SetImportance(Importance importance, DateTimeOffset now)
    {
        Importance = CheckImportance(importance);
        RequiresReadConfirmation |= Importance == Importance.Urgent;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    private static Importance CheckImportance(Importance importance) =>
        Enum.IsDefined(importance) ? importance : throw new ArgumentOutOfRangeException(nameof(importance), importance, "Unknown importance.");

    public void SetReadConfirmationRequired(bool required, DateTimeOffset now)
    {
        RequiresReadConfirmation = required || Importance == Importance.Urgent;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    public void SetCommentsDisabled(bool disabled, DateTimeOffset now)
    {
        CommentsDisabled = disabled;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    /// <summary>When the next reminder may go out, or null when one may go out now.</summary>
    public DateTimeOffset? NextReminderAllowedAt(DateTimeOffset now) =>
        ReadReminderSentAt is { } sent && sent + ReminderInterval > now ? sent + ReminderInterval : null;

    /// <summary>FR-23: records a reminder; refused within 24 hours of the previous one.</summary>
    public void MarkReminderSent(DateTimeOffset now)
    {
        if (!RequiresReadConfirmation || !IsPublished)
        {
            throw new InvalidOperationException("Only published posts that ask for confirmation send reminders.");
        }

        if (NextReminderAllowedAt(now) is not null)
        {
            throw new InvalidOperationException("A reminder was sent less than 24 hours ago.");
        }

        ReadReminderSentAt = Guard.Utc(now, nameof(now));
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

    /// <summary>FR-80, CT-100: hidden by a moderator; only the author and moderators still see it.</summary>
    public DateTimeOffset? HiddenAt { get; private set; }

    public Guid? HiddenBy { get; private set; }

    public bool IsHidden => HiddenAt is not null;

    public void Hide(Guid moderatorId, DateTimeOffset now)
    {
        HiddenBy = Guard.NotEmpty(moderatorId, nameof(moderatorId));
        HiddenAt = Guard.Utc(now, nameof(now));
    }

    public void Unhide()
    {
        HiddenAt = null;
        HiddenBy = null;
    }

    public void MarkDeleted(DateTimeOffset deletedAt)
    {
        DeletedAt = Guard.Utc(deletedAt, nameof(deletedAt));
        UpdatedAt = deletedAt;
    }

    private static string CheckBody(string? body) =>
        body is { Length: > MaxBodyLength } ? throw new ArgumentException($"Body is longer than {MaxBodyLength} characters.", nameof(body)) : body ?? string.Empty;
}
