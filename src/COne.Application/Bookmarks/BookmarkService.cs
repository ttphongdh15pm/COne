using COne.Application.Authorization;
using COne.Application.Posts;
using COne.Domain.Bookmarks;

namespace COne.Application.Bookmarks;

/// <summary>Personal bookmarks (CT-072, FR-55): private, so nothing here checks or shows other users.</summary>
public sealed class BookmarkService(IPostRepository posts, IBookmarkRepository bookmarks, CommunityAuthorizer authorizer, TimeProvider timeProvider)
{
    public const int MaxPageSize = 100;

    /// <summary>Saves or un-saves a published post. Saving twice keeps one bookmark.</summary>
    public async Task<PostStatusCode> SetPostSavedAsync(CurrentUser user, Guid communityId, Guid postId, bool saved, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        // CT-100: a hidden post cannot be saved by those who may not see it; un-saving always works.
        if (post is not { IsPublished: true } || (saved && !await authorizer.CanSeeAsync(user, post, cancellationToken).ConfigureAwait(false)))
        {
            return PostStatusCode.NotFound;
        }

        var existing = await bookmarks.FindAsync(user.UserId, BookmarkTarget.Post, postId, cancellationToken).ConfigureAwait(false);
        if (saved && existing is null)
        {
            bookmarks.Add(Bookmark.Create(user.UserId, BookmarkTarget.Post, postId, communityId, timeProvider.GetUtcNow()));
        }
        else if (!saved && existing is not null)
        {
            bookmarks.Remove(existing);
        }

        await bookmarks.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return PostStatusCode.Ok;
    }

    public Task<IReadOnlySet<Guid>> ListSavedPostsAsync(CurrentUser user, IReadOnlyCollection<Guid> postIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return bookmarks.ListSavedAsync(user.UserId, BookmarkTarget.Post, postIds, cancellationToken);
    }

    public Task<SavedPage> ListAsync(CurrentUser user, BookmarkTarget? type, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var text = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        return bookmarks.ListAsync(user.UserId, type, text, timeProvider.GetUtcNow(), (page - 1) * pageSize, pageSize, cancellationToken);
    }
}
