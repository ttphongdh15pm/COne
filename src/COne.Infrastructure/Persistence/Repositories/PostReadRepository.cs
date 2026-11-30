using COne.Application.Posts;
using COne.Domain.Notifications;
using COne.Domain.Posts;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class PostReadRepository(AppDbContext context) : IPostReadRepository
{
    public async Task RecordViewsAsync(Guid userId, IReadOnlyCollection<Guid> postIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // The unique (post_id, user_id) index keeps the first view; a feed page holds at most 50 posts.
        foreach (var postId in postIds)
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO post_reads (id, post_id, user_id, viewed_at) VALUES ({Guid.CreateVersion7()}, {postId}, {userId}, {now}) ON CONFLICT (post_id, user_id) DO NOTHING",
                cancellationToken);
        }
    }

    public Task<int> CountUnreadImportantAsync(Guid communityId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.Posts.AsNoTracking()
            .Where(p => p.CommunityId == communityId && p.Status == PostStatus.Published && p.Importance != Importance.Normal
                        && p.AuthorId != userId && (p.ExpiresAt == null || p.ExpiresAt > now) && p.HiddenAt == null
                        && !context.PostReads.Any(r => r.PostId == p.Id && r.UserId == userId))
            .CountAsync(cancellationToken);

    // The same posts as the home feed (PostRepository.ListHomeAsync), counted like the community badge above.
    public Task<int> CountUnreadImportantHomeAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        (from p in context.Posts.AsNoTracking()
         join community in context.Communities.AsNoTracking() on p.CommunityId equals community.Id
         join membership in context.Memberships.AsNoTracking() on p.CommunityId equals membership.CommunityId
         where membership.UserId == userId && (membership.ExpiresAt == null || membership.ExpiresAt > now) && !community.IsArchived
               && p.Status == PostStatus.Published && p.Importance != Importance.Normal && p.AuthorId != userId
               && (p.ExpiresAt == null || p.ExpiresAt > now) && p.HiddenAt == null
               && !context.PostReads.Any(r => r.PostId == p.Id && r.UserId == userId)
         select p.Id)
        .CountAsync(cancellationToken);

    public Task<PostRead?> FindAsync(Guid postId, Guid userId, CancellationToken cancellationToken) =>
        context.PostReads.FirstOrDefaultAsync(r => r.PostId == postId && r.UserId == userId, cancellationToken);

    public async Task<IReadOnlySet<Guid>> ListConfirmedAsync(Guid userId, IReadOnlyCollection<Guid> postIds, CancellationToken cancellationToken) =>
        (await context.PostReads.AsNoTracking()
            .Where(r => r.UserId == userId && postIds.Contains(r.PostId) && r.ConfirmedAt != null)
            .Select(r => r.PostId)
            .ToListAsync(cancellationToken))
        .ToHashSet();

    public async Task<IReadOnlyList<ReaderRow>> ListAudienceAsync(
        Guid communityId, Guid postId, Guid exceptUserId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rows = await (
                from membership in context.Memberships.AsNoTracking()
                join user in context.Users.AsNoTracking() on membership.UserId equals user.Id
                join read in context.PostReads.AsNoTracking().Where(r => r.PostId == postId) on user.Id equals read.UserId into reads
                from read in reads.DefaultIfEmpty()
                where membership.CommunityId == communityId && membership.UserId != exceptUserId
                      && (membership.ExpiresAt == null || membership.ExpiresAt > now)
                orderby user.DisplayName, user.Email
                select new { user, ViewedAt = read == null ? (DateTimeOffset?)null : read.ViewedAt, ConfirmedAt = read == null ? null : read.ConfirmedAt })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new ReaderRow(r.user, r.ViewedAt, r.ConfirmedAt))];
    }

    public void Add(PostRead read) => context.PostReads.Add(read);

    public void Add(Notification notification) => context.Notifications.Add(notification);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
