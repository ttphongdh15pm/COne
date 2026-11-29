using COne.Domain.Notifications;
using COne.Domain.Posts;

namespace COne.Application.Notifications;

/// <summary>What the fan-out needs to know about a post.</summary>
public sealed record PostToAnnounce(Guid PostId, Guid CommunityId, string CommunityName, Guid AuthorId, string Title, Importance Importance);

/// <summary>Port implemented in Infrastructure (CT-080).</summary>
public interface INotificationRepository
{
    /// <summary>A published, not deleted post; null otherwise.</summary>
    Task<PostToAnnounce?> FindPublishedPostAsync(Guid postId, CancellationToken cancellationToken);

    /// <summary>
    /// Up to <paramref name="take"/> active users whose membership of the community has not expired at <paramref name="now"/>,
    /// except <paramref name="exceptUserId"/>, who have no notification of any of <paramref name="types"/> for
    /// <paramref name="targetId"/> yet.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListMembersToNotifyAsync(
        Guid communityId,
        Guid exceptUserId,
        IReadOnlyCollection<string> types,
        Guid targetId,
        int take,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    void Add(Notification notification);

    /// <summary>
    /// Saves and forgets the tracked rows, so long fan-outs keep a small memory footprint. Throws when a second run saved
    /// the same member first (unique index): the job then fails and Hangfire's retry continues without duplicates.
    /// </summary>
    Task SaveBatchAsync(CancellationToken cancellationToken);
}
