using COne.Domain.Notifications;
using COne.Domain.Posts;
using COne.Domain.Users;

namespace COne.Application.Posts;

/// <summary>A member who should read a post, with what they did (FR-23).</summary>
public sealed record ReaderRow(User User, DateTimeOffset? ViewedAt, DateTimeOffset? ConfirmedAt);

/// <summary>Port for who has seen and confirmed posts (CT-032).</summary>
public interface IPostReadRepository
{
    /// <summary>Records that the user saw these posts; already recorded views are kept as they are.</summary>
    Task RecordViewsAsync(Guid userId, IReadOnlyCollection<Guid> postIds, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// FR-27: published, not expired, important or urgent posts of the community that the user has not opened. The user's own
    /// posts do not count.
    /// </summary>
    Task<int> CountUnreadImportantAsync(Guid communityId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The same count over every post of the user's home feed (CT-035).</summary>
    Task<int> CountUnreadImportantHomeAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<PostRead?> FindAsync(Guid postId, Guid userId, CancellationToken cancellationToken);

    /// <summary>Which of these posts the user has confirmed.</summary>
    Task<IReadOnlySet<Guid>> ListConfirmedAsync(Guid userId, IReadOnlyCollection<Guid> postIds, CancellationToken cancellationToken);

    /// <summary>Active members of the community except <paramref name="exceptUserId"/> (the author), ordered by name.</summary>
    Task<IReadOnlyList<ReaderRow>> ListAudienceAsync(Guid communityId, Guid postId, Guid exceptUserId, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(PostRead read);

    void Add(Notification notification);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
