using COne.Domain.Common;

namespace COne.Domain.Posts;

/// <summary>FR-50: comments with one level of replies.</summary>
public sealed class Comment : Entity, ISoftDeletable
{
    public const int MaxBodyLength = 10_000;

    private Comment()
    {
    }

    public Guid PostId { get; private set; }

    /// <summary>Null for a top-level comment.</summary>
    public Guid? ParentId { get; private set; }

    public Guid AuthorId { get; private set; }

    public string BodyMarkdown { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Comment Create(Guid postId, Guid? parentId, Guid authorId, string bodyMarkdown, DateTimeOffset now) => new()
    {
        PostId = Guard.NotEmpty(postId, nameof(postId)),
        ParentId = parentId is { } p ? Guard.NotEmpty(p, nameof(parentId)) : null,
        AuthorId = Guard.NotEmpty(authorId, nameof(authorId)),
        BodyMarkdown = Guard.Text(bodyMarkdown, MaxBodyLength, nameof(bodyMarkdown)),
        CreatedAt = Guard.Utc(now, nameof(now)),
        UpdatedAt = now,
    };

    public void MarkDeleted(DateTimeOffset deletedAt)
    {
        DeletedAt = Guard.Utc(deletedAt, nameof(deletedAt));
        UpdatedAt = deletedAt;
    }
}
