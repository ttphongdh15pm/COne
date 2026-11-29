namespace COne.Contracts.Users;

/// <summary>Bookmark types (FR-55). Events and documents come with their own tickets.</summary>
public static class BookmarkTypes
{
    public const string Post = "Post";
    public const string Event = "Event";
    public const string Document = "Document";
}

/// <summary>One item on the "Saved" page (CT-072). <see cref="Importance"/> is set for announcements.</summary>
public sealed record SavedItemResponse(Guid BookmarkId, string Type, Guid TargetId, Guid CommunityId, string CommunityName, string Title, string? Importance, DateTimeOffset SavedAt);
