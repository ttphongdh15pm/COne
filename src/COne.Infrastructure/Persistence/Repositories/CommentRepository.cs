using COne.Application.Posts;
using COne.Domain.Notifications;
using COne.Domain.Posts;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class CommentRepository(AppDbContext context) : ICommentRepository
{
    /// <summary>Enough for any announcement; a thread this long is read on its page, not loaded piece by piece.</summary>
    public const int MaxComments = 1000;

    public async Task<IReadOnlyList<CommentRow>> ListAsync(Guid postId, CancellationToken cancellationToken)
    {
        var rows = await (
                from comment in context.Comments.AsNoTracking().IgnoreQueryFilters()
                join author in context.Users.AsNoTracking() on comment.AuthorId equals author.Id
                where comment.PostId == postId
                orderby comment.CreatedAt, comment.Id
                select new { comment, author })
            .Take(MaxComments)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new CommentRow(r.comment, r.author))];
    }

    public Task<Comment?> FindAsync(Guid postId, Guid commentId, CancellationToken cancellationToken) =>
        context.Comments.FirstOrDefaultAsync(c => c.PostId == postId && c.Id == commentId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> FindMemberNamesAsync(
        Guid communityId, IReadOnlyCollection<Guid> userIds, DateTimeOffset now, CancellationToken cancellationToken) =>
        await (
                from membership in context.Memberships.AsNoTracking()
                join user in context.Users.AsNoTracking() on membership.UserId equals user.Id
                where membership.CommunityId == communityId && userIds.Contains(user.Id)
                      && (membership.ExpiresAt == null || membership.ExpiresAt > now)
                select new { user.Id, user.DisplayName })
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);

    public void Add(Comment comment) => context.Comments.Add(comment);

    public void Add(Notification notification) => context.Notifications.Add(notification);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
