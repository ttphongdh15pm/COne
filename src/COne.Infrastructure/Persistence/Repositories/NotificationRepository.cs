using COne.Application.Notifications;
using COne.Domain.Notifications;
using COne.Domain.Posts;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class NotificationRepository(AppDbContext context) : INotificationRepository
{
    // The post's query filter hides deleted posts; a post hidden by a moderator is not announced either (CT-100).
    public Task<PostToAnnounce?> FindPublishedPostAsync(Guid postId, CancellationToken cancellationToken) =>
        (from post in context.Posts.AsNoTracking()
         join community in context.Communities.AsNoTracking() on post.CommunityId equals community.Id
         where post.Id == postId && post.Status == PostStatus.Published && post.HiddenAt == null
         select new PostToAnnounce(post.Id, post.CommunityId, community.Name, post.AuthorId, post.Title, post.Importance))
        .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListMembersToNotifyAsync(
        Guid communityId,
        Guid exceptUserId,
        IReadOnlyCollection<string> types,
        Guid targetId,
        int take,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await (from membership in context.Memberships.AsNoTracking()
               join user in context.Users.AsNoTracking() on membership.UserId equals user.Id
               where membership.CommunityId == communityId && membership.UserId != exceptUserId && user.IsActive
                     && (membership.ExpiresAt == null || membership.ExpiresAt > now)
                     && !context.Notifications.Any(n => n.UserId == membership.UserId && types.Contains(n.Type) && n.TargetId == targetId)
               orderby membership.UserId
               select membership.UserId)
            .Take(take)
            .ToListAsync(cancellationToken);

    public void Add(Notification notification) => context.Notifications.Add(notification);

    public async Task SaveBatchAsync(CancellationToken cancellationToken)
    {
        await context.SaveChangesAsync(cancellationToken);
        context.ChangeTracker.Clear();
    }
}
