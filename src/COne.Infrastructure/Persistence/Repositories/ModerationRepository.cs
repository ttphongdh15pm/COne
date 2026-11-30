using COne.Application.Moderation;
using COne.Domain.Moderation;
using COne.Domain.Notifications;
using COne.Domain.Posts;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class ModerationRepository(AppDbContext context) : IModerationRepository
{
    private const int MaxQueueItems = 200;

    public Task<Post?> FindPostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken) =>
        context.Posts.FirstOrDefaultAsync(p => p.Id == postId && p.CommunityId == communityId && p.Status == PostStatus.Published, cancellationToken);

    public Task<Comment?> FindCommentAsync(Guid communityId, Guid postId, Guid commentId, CancellationToken cancellationToken) =>
        (from comment in context.Comments
         join post in context.Posts on comment.PostId equals post.Id
         where comment.Id == commentId && comment.PostId == postId && post.CommunityId == communityId && post.Status == PostStatus.Published
         select comment)
        .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> HasOpenReportAsync(Guid reporterId, ReportTarget targetType, Guid targetId, CancellationToken cancellationToken) =>
        context.ContentReports.AnyAsync(
            r => r.ReporterId == reporterId && r.TargetType == targetType && r.TargetId == targetId && r.Status == ReportStatus.Open,
            cancellationToken);

    public void Add(ContentReport report) => context.ContentReports.Add(report);

    public async Task<IReadOnlyList<ContentReport>> ListOpenAsync(
        Guid communityId, ReportTarget targetType, Guid targetId, CancellationToken cancellationToken) =>
        await context.ContentReports
            .Where(r => r.CommunityId == communityId && r.TargetType == targetType && r.TargetId == targetId && r.Status == ReportStatus.Open)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ReportQueueItem>> ListQueueAsync(Guid communityId, CancellationToken cancellationToken)
    {
        var reports = await context.ContentReports.AsNoTracking()
            .Where(r => r.CommunityId == communityId && r.Status == ReportStatus.Open)
            .OrderBy(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
        var groups = reports.GroupBy(r => (r.TargetType, r.TargetId)).Take(MaxQueueItems).ToList();
        var postIds = groups.Select(g => g.First().PostId).Distinct().ToList();
        var commentIds = groups.Where(g => g.Key.TargetType == ReportTarget.Comment).Select(g => g.Key.TargetId).ToList();

        // Deleted posts and comments drop out through their query filters: there is nothing left to decide.
        var posts = await context.Posts.AsNoTracking().Where(p => postIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
        var comments = await context.Comments.AsNoTracking()
            .Where(c => commentIds.Contains(c.Id) && c.DeletedAt == null)
            .ToDictionaryAsync(c => c.Id, cancellationToken);
        var authorIds = posts.Values.Select(p => p.AuthorId).Concat(comments.Values.Select(c => c.AuthorId)).Distinct().ToList();
        var names = await context.Users.AsNoTracking().Where(u => authorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);

        var items = new List<ReportQueueItem>();
        foreach (var group in groups)
        {
            var first = group.First();
            if (!posts.TryGetValue(first.PostId, out var post))
            {
                continue;
            }

            if (group.Key.TargetType == ReportTarget.Post)
            {
                items.Add(new ReportQueueItem(
                    ReportTarget.Post, post.Id, post.Id, post.Title, null, post.AuthorId, names.GetValueOrDefault(post.AuthorId, string.Empty),
                    post.IsHidden, [.. group]));
            }
            else if (comments.TryGetValue(group.Key.TargetId, out var comment))
            {
                items.Add(new ReportQueueItem(
                    ReportTarget.Comment, comment.Id, post.Id, post.Title, comment.BodyHtml, comment.AuthorId,
                    names.GetValueOrDefault(comment.AuthorId, string.Empty), comment.IsHidden, [.. group]));
            }
        }

        return items;
    }

    // The same items as the queue: reports of content deleted in the meantime do not count.
    public async Task<int> CountQueueAsync(Guid communityId, CancellationToken cancellationToken) =>
        (await ListQueueAsync(communityId, cancellationToken)).Count;

    public void AddNotification(Notification notification) => context.Notifications.Add(notification);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
