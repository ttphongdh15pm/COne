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
        return row is null ? null : new PostRow(row.post, row.author, await ListAttachmentsAsync(row.post.Id, cancellationToken));
    }

    public async Task<PostPage> ListPublishedAsync(Guid communityId, Guid? channelId, int skip, int take, CancellationToken cancellationToken)
    {
        var query =
            from post in context.Posts.AsNoTracking()
            join author in context.Users.AsNoTracking() on post.AuthorId equals author.Id
            where post.CommunityId == communityId && post.Status == PostStatus.Published && (channelId == null || post.ChannelId == channelId)
            select new { post, author };

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(r => r.post.IsPinned).ThenByDescending(r => r.post.PublishAt)
            .Skip(skip).Take(take)
            .ToListAsync(cancellationToken);
        return new PostPage(await WithAttachmentsAsync([.. rows.Select(r => (r.post, r.author))], cancellationToken), total);
    }

    public async Task<IReadOnlyList<PostRow>> ListDraftsAsync(Guid communityId, Guid authorId, CancellationToken cancellationToken)
    {
        var rows = await (
                from post in context.Posts.AsNoTracking()
                join author in context.Users.AsNoTracking() on post.AuthorId equals author.Id
                where post.CommunityId == communityId && post.AuthorId == authorId && post.Status == PostStatus.Draft
                orderby post.UpdatedAt descending
                select new { post, author })
            .ToListAsync(cancellationToken);
        return await WithAttachmentsAsync([.. rows.Select(r => (r.post, r.author))], cancellationToken);
    }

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
        return [.. rows.Select(r => new PostRow(r.Post, r.Author, [.. attachments[r.Post.Id]]))];
    }
}
