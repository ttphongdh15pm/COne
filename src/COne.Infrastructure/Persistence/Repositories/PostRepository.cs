using COne.Application.Files;
using COne.Application.Posts;
using COne.Domain.Communities;
using COne.Domain.Posts;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class PostRepository(AppDbContext context) : IPostRepository
{
    public Task<Channel?> FindChannelAsync(Guid communityId, Guid channelId, CancellationToken cancellationToken) =>
        context.Channels.FirstOrDefaultAsync(c => c.Id == channelId && c.CommunityId == communityId, cancellationToken);

    public Task<Post?> FindAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        context.Posts.FirstOrDefaultAsync(p => p.Id == postId && p.CommunityId == communityId, cancellationToken);

    public async Task<PostRow?> FindRowAsync(Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        var row = await (
                from post in context.Posts.AsNoTracking()
                join author in context.Users.AsNoTracking() on post.AuthorId equals author.Id
                where post.Id == postId && post.CommunityId == communityId
                select new { post, author })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var attachments = await ListAttachmentsAsync(row.post.Id, cancellationToken);
        return new PostRow(row.post, row.author, attachments, await ScansAsync([row.post], attachments, cancellationToken));
    }

    public async Task<PostPage> ListPublishedAsync(
        Guid communityId, Guid? channelId, bool expired, DateTimeOffset now, int skip, int take, CancellationToken cancellationToken,
        bool importantOnly = false, Guid? viewerId = null, bool seeHidden = false)
    {
        var query =
            from post in context.Posts.AsNoTracking()
            join author in context.Users.AsNoTracking() on post.AuthorId equals author.Id
            where post.CommunityId == communityId && post.Status == PostStatus.Published && (channelId == null || post.ChannelId == channelId)
                  && (expired ? post.ExpiresAt != null && post.ExpiresAt <= now : post.ExpiresAt == null || post.ExpiresAt > now)
                  && (!importantOnly || post.Importance != Importance.Normal)
                  && (seeHidden || post.HiddenAt == null || post.AuthorId == viewerId)
            select new { post, author };

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            // FR-26: pinned first, then urgent, then important, then the rest; newest first within each group.
            .OrderByDescending(r => r.post.IsPinned)
            .ThenByDescending(r => r.post.Importance == Importance.Urgent ? 2 : r.post.Importance == Importance.Important ? 1 : 0)
            .ThenByDescending(r => r.post.PublishAt)
            .Skip(skip).Take(take)
            .ToListAsync(cancellationToken);
        return new PostPage(await WithAttachmentsAsync([.. rows.Select(r => (r.post, r.author))], cancellationToken), total);
    }

    public async Task<PostPage> ListHomeAsync(
        Guid userId, DateTimeOffset now, int skip, int take, bool importantOnly, CancellationToken cancellationToken)
    {
        var query =
            from post in context.Posts.AsNoTracking()
            join community in context.Communities.AsNoTracking() on post.CommunityId equals community.Id
            join membership in context.Memberships.AsNoTracking() on post.CommunityId equals membership.CommunityId
            join author in context.Users.AsNoTracking() on post.AuthorId equals author.Id
            where membership.UserId == userId && (membership.ExpiresAt == null || membership.ExpiresAt > now) && !community.IsArchived
                  && post.Status == PostStatus.Published && (post.ExpiresAt == null || post.ExpiresAt > now)
                  && (!importantOnly || post.Importance != Importance.Normal)
                  && (post.HiddenAt == null || post.AuthorId == userId)
            select new { post, author, community.Name };

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            // The user's decision: urgent, then important, then the rest, newest first in each; pinning counts only in its community.
            .OrderByDescending(r => r.post.Importance == Importance.Urgent ? 2 : r.post.Importance == Importance.Important ? 1 : 0)
            .ThenByDescending(r => r.post.PublishAt)
            .ThenByDescending(r => r.post.Id)
            .Skip(skip).Take(take)
            .ToListAsync(cancellationToken);
        var names = rows.ToDictionary(r => r.post.Id, r => r.Name);
        var items = await WithAttachmentsAsync([.. rows.Select(r => (r.post, r.author))], cancellationToken);
        return new PostPage([.. items.Select(i => i with { CommunityName = names[i.Post.Id] })], total);
    }

    public async Task<IReadOnlyList<PostRow>> ListDraftsAsync(Guid communityId, Guid authorId, CancellationToken cancellationToken)
    {
        var rows = await (
                from post in context.Posts.AsNoTracking()
                join author in context.Users.AsNoTracking() on post.AuthorId equals author.Id
                where post.CommunityId == communityId && post.AuthorId == authorId && post.Status != PostStatus.Published
                orderby post.UpdatedAt descending
                select new { post, author })
            .ToListAsync(cancellationToken);
        return await WithAttachmentsAsync([.. rows.Select(r => (r.post, r.author))], cancellationToken);
    }

    public Task<int> CountPinnedAsync(Guid channelId, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.Posts.CountAsync(
            p => p.ChannelId == channelId && p.IsPinned && p.Status == PostStatus.Published && (p.ExpiresAt == null || p.ExpiresAt > now),
            cancellationToken);

    public async Task<IReadOnlyList<Post>> ListDueAsync(DateTimeOffset now, int take, CancellationToken cancellationToken) =>
        await context.Posts
            .Where(p => p.Status == PostStatus.Scheduled && p.PublishAt <= now)
            .OrderBy(p => p.PublishAt)
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Attachment>> ListAttachmentsAsync(Guid postId, CancellationToken cancellationToken) =>
        await context.Attachments.Where(a => a.PostId == postId).OrderBy(a => a.CreatedAt).ToListAsync(cancellationToken);

    public void Add(Post post) => context.Posts.Add(post);

    public void Add(Attachment attachment) => context.Attachments.Add(attachment);

    public void Remove(Attachment attachment) => context.Attachments.Remove(attachment);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    private async Task<IReadOnlyList<PostRow>> WithAttachmentsAsync(
        IReadOnlyList<(Post Post, Domain.Users.User Author)> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(r => r.Post.Id).ToList();
        var attachments = (await context.Attachments.AsNoTracking().Where(a => ids.Contains(a.PostId)).OrderBy(a => a.CreatedAt).ToListAsync(cancellationToken))
            .ToLookup(a => a.PostId);
        var scans = await ScansAsync([.. rows.Select(r => r.Post)], [.. attachments.SelectMany(a => a)], cancellationToken);
        return [.. rows.Select(r => new PostRow(r.Post, r.Author, [.. attachments[r.Post.Id]], scans))];
    }

    // CT-104: one query for the scan statuses of every file on the page.
    private async Task<FileScanStatuses> ScansAsync(
        IReadOnlyList<Post> posts, IReadOnlyList<Attachment> attachments, CancellationToken cancellationToken)
    {
        var keys = attachments.Select(a => a.StorageKey).Concat(posts.Select(p => p.CoverImageKey).OfType<string>()).Distinct().ToList();
        if (keys.Count == 0)
        {
            return FileScanStatuses.Empty;
        }

        var statuses = await context.FileScans.AsNoTracking()
            .Where(s => keys.Contains(s.StorageKey))
            .ToDictionaryAsync(s => s.StorageKey, s => s.Status, StringComparer.Ordinal, cancellationToken);
        return new FileScanStatuses(statuses);
    }
}
