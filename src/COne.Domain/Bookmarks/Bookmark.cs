using COne.Domain.Common;

namespace COne.Domain.Bookmarks;

/// <summary>What can be saved for later (FR-55). Events and documents are added by their own tickets.</summary>
public enum BookmarkTarget
{
    Post = 0,
    Event = 1,
    Document = 2,
}

/// <summary>FR-55: an item one user saved to read again. Private to that user.</summary>
public sealed class Bookmark : Entity
{
    private Bookmark()
    {
    }

    public Guid UserId { get; private set; }

    public BookmarkTarget TargetType { get; private set; }

    public Guid TargetId { get; private set; }

    /// <summary>The target's community, so a bookmark disappears from the list when the user leaves it.</summary>
    public Guid CommunityId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Bookmark Create(Guid userId, BookmarkTarget targetType, Guid targetId, Guid communityId, DateTimeOffset now) => new()
    {
        UserId = Guard.NotEmpty(userId, nameof(userId)),
        TargetType = Enum.IsDefined(targetType) ? targetType : throw new ArgumentOutOfRangeException(nameof(targetType)),
        TargetId = Guard.NotEmpty(targetId, nameof(targetId)),
        CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
        CreatedAt = Guard.Utc(now, nameof(now)),
    };
}
