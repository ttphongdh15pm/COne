using COne.Domain.Common;

namespace COne.Domain.Posts;

/// <summary>FR-50: comments with one level of replies. The body is HTML cleaned with the comment profile (ADR-0006).</summary>
public sealed class Comment : Entity, ISoftDeletable
{
    public const int MaxBodyLength = 10_000;

    private Comment()
    {
    }

    public Guid PostId { get; private set; }

    /// <summary>Null for a top-level comment; replies always point at a top-level comment (one level).</summary>
    public Guid? ParentId { get; private set; }

    public Guid AuthorId { get; private set; }

    public string BodyHtml { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Set when the author changed the text after posting.</summary>
    public DateTimeOffset? EditedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    /// <param name="postId">The post.</param>
    /// <param name="parent">The comment answered, or null. A reply to a reply joins the same thread (FR-50: one level).</param>
    /// <param name="authorId">Who writes.</param>
    /// <param name="bodyHtml">Cleaned HTML.</param>
    /// <param name="now">Current time (UTC).</param>
    public static Comment Create(Guid postId, Comment? parent, Guid authorId, string bodyHtml, DateTimeOffset now)
    {
        if (parent is not null && parent.PostId != postId)
        {
            throw new ArgumentException("The comment answered belongs to another post.", nameof(parent));
        }

        return new Comment
        {
            PostId = Guard.NotEmpty(postId, nameof(postId)),
            ParentId = parent is null ? null : parent.ParentId ?? parent.Id,
            AuthorId = Guard.NotEmpty(authorId, nameof(authorId)),
            BodyHtml = Guard.Text(bodyHtml, MaxBodyLength, nameof(bodyHtml)),
            CreatedAt = Guard.Utc(now, nameof(now)),
            UpdatedAt = now,
        };
    }

    public void Edit(string bodyHtml, DateTimeOffset now)
    {
        var body = Guard.Text(bodyHtml, MaxBodyLength, nameof(bodyHtml));
        if (IsDeleted)
        {
            throw new InvalidOperationException("A deleted comment cannot be edited.");
        }

        if (body != BodyHtml)
        {
            BodyHtml = body;
            EditedAt = Guard.Utc(now, nameof(now));
            UpdatedAt = now;
        }
    }

    public void MarkDeleted(DateTimeOffset deletedAt)
    {
        DeletedAt = Guard.Utc(deletedAt, nameof(deletedAt));
        UpdatedAt = deletedAt;
    }
}
