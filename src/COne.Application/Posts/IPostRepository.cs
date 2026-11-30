using COne.Application.Files;
using COne.Domain.Communities;
using COne.Domain.Posts;
using COne.Domain.Users;

namespace COne.Application.Posts;

/// <summary>A post with what a reader needs next to it.</summary>
/// <param name="Scans">Virus scan statuses of the post's files (CT-104); files it does not know are pending.</param>
/// <param name="CommunityName">Filled where posts of several communities are listed together (home feed, CT-035).</param>
public sealed record PostRow(
    Post Post, User Author, IReadOnlyList<Attachment> Attachments, FileScanStatuses? Scans = null, string? CommunityName = null);

public sealed record PostPage(IReadOnlyList<PostRow> Items, int Total);

/// <summary>Port implemented in Infrastructure (CT-030).</summary>
public interface IPostRepository
{
    Task<Channel?> FindChannelAsync(Guid communityId, Guid channelId, CancellationToken cancellationToken);

    /// <summary>Tracked, so changes are saved by <see cref="SaveChangesAsync"/>. Soft-deleted posts are not found.</summary>
    Task<Post?> FindAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    Task<PostRow?> FindRowAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    /// <summary>
    /// Published posts, pinned first, newest first. <paramref name="channelId"/> null = whole community.
    /// <paramref name="expired"/> false = the feed (not expired at <paramref name="now"/>), true = the archive of expired posts.
    /// <paramref name="importantOnly"/> keeps important and urgent posts only (FR-27).
    /// Posts hidden by a moderator (CT-100) are left out, except the viewer's own and for <paramref name="seeHidden"/>.
    /// </summary>
    Task<PostPage> ListPublishedAsync(
        Guid communityId, Guid? channelId, bool expired, DateTimeOffset now, int skip, int take, CancellationToken cancellationToken,
        bool importantOnly = false, Guid? viewerId = null, bool seeHidden = false);

    /// <summary>
    /// CT-035, the home feed: published, unexpired posts of every non-archived community where the user is an active member,
    /// urgent first, then important, then the rest, newest first in each; pinning does not count here (the user's decision).
    /// Hidden posts (CT-100) only show to their author. Rows carry the community name.
    /// </summary>
    Task<PostPage> ListHomeAsync(Guid userId, DateTimeOffset now, int skip, int take, bool importantOnly, CancellationToken cancellationToken);

    /// <summary>The author's drafts and scheduled posts.</summary>
    Task<IReadOnlyList<PostRow>> ListDraftsAsync(Guid communityId, Guid authorId, CancellationToken cancellationToken);

    Task<int> CountPinnedAsync(Guid channelId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Scheduled posts whose time has come, oldest first, tracked.</summary>
    Task<IReadOnlyList<Post>> ListDueAsync(DateTimeOffset now, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<Attachment>> ListAttachmentsAsync(Guid postId, CancellationToken cancellationToken);

    void Add(Post post);

    void Add(Attachment attachment);

    void Remove(Attachment attachment);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
