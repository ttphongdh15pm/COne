using COne.Domain.Posts;

namespace COne.Infrastructure.Persistence.Repositories;

/// <summary>
/// CT-035: the posts a user's home feed draws from, shared by the feed and its unread badge so the two cannot drift apart:
/// published, unexpired posts of non-archived communities where the user has an active membership. Soft-deleted posts are
/// left out by the posts' query filter. Callers add their own rule for hidden posts (CT-100).
/// </summary>
internal static class HomeFeedQuery
{
    public static IQueryable<Post> Posts(AppDbContext context, Guid userId, DateTimeOffset now) =>
        from post in context.Posts
        join community in context.Communities on post.CommunityId equals community.Id
        join membership in context.Memberships on post.CommunityId equals membership.CommunityId
        where membership.UserId == userId && (membership.ExpiresAt == null || membership.ExpiresAt > now) && !community.IsArchived
              && post.Status == PostStatus.Published && (post.ExpiresAt == null || post.ExpiresAt > now)
        select post;
}
