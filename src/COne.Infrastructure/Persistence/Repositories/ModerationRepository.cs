using COne.Application.Moderation;
using COne.Domain.Moderation;
using COne.Domain.Notifications;
using COne.Domain.Posts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class ModerationRepository(AppDbContext context) : IModerationRepository
{
    private const int MaxQueueItems = 200;
    private const string OpenReportIndex = "ux_content_reports_open";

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

    public async Task<bool> TryAddAsync(ContentReport report, CancellationToken cancellationToken)
    {
        context.ContentReports.Add(report);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: OpenReportIndex,
        })
        {
            // A second request of the same reporter won the race: that report stands, this one is a duplicate.
            context.Entry(report).State = EntityState.Detached;
            return false;
        }
    }

    // FOR UPDATE: a concurrent resolve waits for this transaction, then sees the rows as resolved and gets none.
    public async Task<IReadOnlyList<ContentReport>> LockOpenAsync(
        Guid communityId, ReportTarget targetType, Guid targetId, CancellationToken cancellationToken)
    {
        var type = targetType.ToString();
        var open = nameof(ReportStatus.Open);
        return await context.ContentReports
            .FromSql($"""
                SELECT * FROM content_reports
                WHERE community_id = {communityId} AND target_type = {type} AND target_id = {targetId} AND status = {open}
                ORDER BY created_at
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);
    }

    public async Task<IModerationTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        new Transaction(await context.Database.BeginTransactionAsync(cancellationToken));

    public async Task<IReadOnlyList<ReportQueueItem>> ListQueueAsync(Guid communityId, Guid moderatorId, CancellationToken cancellationToken)
    {
        var reports = await context.ContentReports.AsNoTracking()
            .Where(r => r.CommunityId == communityId && r.Status == ReportStatus.Open)
            .OrderBy(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
        var groups = reports.GroupBy(r => (r.TargetType, r.TargetId)).ToList();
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
                if (post.AuthorId == moderatorId)
                {
                    continue;
                }

                items.Add(new ReportQueueItem(
                    ReportTarget.Post, post.Id, post.Id, post.Title, null, post.AuthorId, names.GetValueOrDefault(post.AuthorId, string.Empty),
                    post.IsHidden, [.. group]));
            }
            else if (comments.TryGetValue(group.Key.TargetId, out var comment) && comment.AuthorId != moderatorId)
            {
                items.Add(new ReportQueueItem(
                    ReportTarget.Comment, comment.Id, post.Id, post.Title, comment.BodyHtml, comment.AuthorId,
                    names.GetValueOrDefault(comment.AuthorId, string.Empty), comment.IsHidden, [.. group]));
            }
        }

        return [.. items.Take(MaxQueueItems)];
    }

    // The same items as the queue, counted in the database: reports of content deleted in the meantime do not count.
    public Task<int> CountQueueAsync(Guid communityId, Guid moderatorId, CancellationToken cancellationToken) =>
        context.ContentReports.AsNoTracking()
            .Where(r => r.CommunityId == communityId && r.Status == ReportStatus.Open)
            .Where(r => (r.TargetType == ReportTarget.Post && context.Posts.Any(p => p.Id == r.PostId && p.AuthorId != moderatorId))
                        || (r.TargetType == ReportTarget.Comment && context.Posts.Any(p => p.Id == r.PostId)
                            && context.Comments.Any(c => c.Id == r.TargetId && c.DeletedAt == null && c.AuthorId != moderatorId)))
            .Select(r => new { r.TargetType, r.TargetId })
            .Distinct()
            .CountAsync(cancellationToken);

    public void AddNotification(Notification notification) => context.Notifications.Add(notification);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    private sealed class Transaction(IDbContextTransaction transaction) : IModerationTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
