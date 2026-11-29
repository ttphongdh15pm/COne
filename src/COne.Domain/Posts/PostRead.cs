using COne.Domain.Common;

namespace COne.Domain.Posts;

/// <summary>Who has seen / confirmed a post (FR-23).</summary>
public sealed class PostRead : Entity
{
    private PostRead()
    {
    }

    public Guid PostId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset ViewedAt { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public static PostRead Create(Guid postId, Guid userId, DateTimeOffset now) => new()
    {
        PostId = Guard.NotEmpty(postId, nameof(postId)),
        UserId = Guard.NotEmpty(userId, nameof(userId)),
        ViewedAt = Guard.Utc(now, nameof(now)),
    };

    public bool IsConfirmed => ConfirmedAt is not null;

    /// <summary>FR-23: the reader confirms once; later calls change nothing and return false.</summary>
    public bool Confirm(DateTimeOffset now)
    {
        if (IsConfirmed)
        {
            return false;
        }

        ConfirmedAt = Guard.Utc(now, nameof(now));
        return true;
    }
}
