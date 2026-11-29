using COne.Domain.Bookmarks;

namespace COne.Application.Bookmarks;

/// <summary>A saved item as the "Saved" page shows it. Only items the user can still open are listed.</summary>
public sealed record SavedItem(Guid BookmarkId, BookmarkTarget Type, Guid TargetId, Guid CommunityId, string CommunityName, string Title, string Importance, DateTimeOffset SavedAt);

public sealed record SavedPage(IReadOnlyList<SavedItem> Items, int Total);

/// <summary>Port for bookmarks (CT-072).</summary>
public interface IBookmarkRepository
{
    Task<Bookmark?> FindAsync(Guid userId, BookmarkTarget type, Guid targetId, CancellationToken cancellationToken);

    /// <summary>Which of these targets the user saved.</summary>
    Task<IReadOnlySet<Guid>> ListSavedAsync(Guid userId, BookmarkTarget type, IReadOnlyCollection<Guid> targetIds, CancellationToken cancellationToken);

    /// <summary>
    /// Newest first. Only published, not deleted posts in communities where the user is still an active member;
    /// <paramref name="search"/> matches part of the title, ignoring case.
    /// </summary>
    Task<SavedPage> ListAsync(Guid userId, BookmarkTarget? type, string? search, DateTimeOffset now, int skip, int take, CancellationToken cancellationToken);

    void Add(Bookmark bookmark);

    void Remove(Bookmark bookmark);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
