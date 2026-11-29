using COne.Domain.Notifications;

namespace COne.Application.Notifications;

/// <summary>
/// FR-60, CT-080: tells every member of the community about a newly published post, in batches. Runs in the Worker.
/// Idempotent: a retry or a second run skips members who were already notified about this post.
/// The type is chosen when the job runs, from the post's importance at that time.
/// </summary>
public sealed class PostNotificationJob(INotificationRepository notifications, TimeProvider timeProvider)
{
    public const int BatchSize = 500;

    /// <returns>How many notifications were written.</returns>
    public async Task<int> RunAsync(Guid postId, CancellationToken cancellationToken)
    {
        var post = await notifications.FindPublishedPostAsync(postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return 0;
        }

        var (type, priority) = PostNotificationTypes.For(post.Importance);
        var written = 0;
        while (true)
        {
            // Each batch is saved before the next query, which leaves out everyone already notified: that pages through
            // the members and makes a retry pick up where a failed run stopped.
            var now = timeProvider.GetUtcNow();
            var members = await notifications.ListMembersToNotifyAsync(
                post.CommunityId, post.AuthorId, PostNotificationTypes.All, post.PostId, BatchSize, now, cancellationToken).ConfigureAwait(false);
            foreach (var userId in members)
            {
                notifications.Add(Notification.Create(
                    userId, type, post.Title, PostNotificationTypes.PostTarget, post.PostId, now, priority, post.CommunityName));
            }

            await notifications.SaveBatchAsync(cancellationToken).ConfigureAwait(false);
            written += members.Count;
            if (members.Count < BatchSize)
            {
                return written;
            }
        }
    }
}
