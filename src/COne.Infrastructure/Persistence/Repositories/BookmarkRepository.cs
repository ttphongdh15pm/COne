using COne.Application.Bookmarks;
using COne.Domain.Bookmarks;
using COne.Domain.Posts;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class BookmarkRepository(AppDbContext context) : IBookmarkRepository
{
    public Task<Bookmark?> FindAsync(Guid userId, BookmarkTarget type, Guid targetId, CancellationToken cancellationToken) =>
        context.Bookmarks.FirstOrDefaultAsync(b => b.UserId == userId && b.TargetType == type && b.TargetId == targetId, cancellationToken);

    public async Task<IReadOnlySet<Guid>> ListSavedAsync(
        Guid userId, BookmarkTarget type, IReadOnlyCollection<Guid> targetIds, CancellationToken cancellationToken) =>
        targetIds.Count == 0
            ? new HashSet<Guid>()
            : (await context.Bookmarks.AsNoTracking()
                .Where(b => b.UserId == userId && b.TargetType == type && targetIds.Contains(b.TargetId))
                .Select(b => b.TargetId)
                .ToListAsync(cancellationToken)).ToHashSet();

    public async Task<SavedPage> ListAsync(
        Guid userId, BookmarkTarget? type, string? search, DateTimeOffset now, int skip, int take, CancellationToken cancellationToken)
    {
        // Posts only for now; events and documents join here when they can be saved (CT-060, CT-050).
        if (type is not (null or BookmarkTarget.Post))
        {
            return new SavedPage([], 0);
        }

        // The post's query filter hides deleted posts; the membership keeps out communities the user has left.
        var query =
            from bookmark in context.Bookmarks.AsNoTracking()
            join post in context.Posts.AsNoTracking() on bookmark.TargetId equals post.Id
            join community in context.Communities.AsNoTracking() on post.CommunityId equals community.Id
            join membership in context.Memberships.AsNoTracking() on new { post.CommunityId, bookmark.UserId } equals new { membership.CommunityId, membership.UserId }
            where bookmark.UserId == userId && bookmark.TargetType == BookmarkTarget.Post && post.Status == PostStatus.Published
                  && (post.HiddenAt == null || post.AuthorId == userId)
                  && (membership.ExpiresAt == null || membership.ExpiresAt > now)
            select new { bookmark, post, community };

        if (search is not null)
        {
            var pattern = "%" + search.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal) + "%";
            query = query.Where(r => EF.Functions.ILike(r.post.Title, pattern, "\\"));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(r => r.bookmark.CreatedAt).ThenByDescending(r => r.bookmark.Id).Skip(skip).Take(take).ToListAsync(cancellationToken);
        return new SavedPage(
            [.. rows.Select(r => new SavedItem(
                r.bookmark.Id, BookmarkTarget.Post, r.post.Id, r.community.Id, r.community.Name, r.post.Title, r.post.Importance.ToString(), r.bookmark.CreatedAt))],
            total);
    }

    public void Add(Bookmark bookmark) => context.Bookmarks.Add(bookmark);

    public void Remove(Bookmark bookmark) => context.Bookmarks.Remove(bookmark);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
