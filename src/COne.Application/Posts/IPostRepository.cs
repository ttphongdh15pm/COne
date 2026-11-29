using COne.Domain.Communities;
using COne.Domain.Posts;
using COne.Domain.Users;

namespace COne.Application.Posts;

/// <summary>A post with what a reader needs next to it.</summary>
public sealed record PostRow(Post Post, User Author, IReadOnlyList<Attachment> Attachments);

public sealed record PostPage(IReadOnlyList<PostRow> Items, int Total);

/// <summary>Port implemented in Infrastructure (CT-030).</summary>
public interface IPostRepository
{
    Task<Channel?> FindChannelAsync(Guid communityId, Guid channelId, CancellationToken cancellationToken);

    /// <summary>Tracked, so changes are saved by <see cref="SaveChangesAsync"/>. Soft-deleted posts are not found.</summary>
    Task<Post?> FindAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    Task<PostRow?> FindRowAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    /// <summary>Published posts, pinned first, newest first. <paramref name="channelId"/> null = whole community.</summary>
    Task<PostPage> ListPublishedAsync(Guid communityId, Guid? channelId, int skip, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<PostRow>> ListDraftsAsync(Guid communityId, Guid authorId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Attachment>> ListAttachmentsAsync(Guid postId, CancellationToken cancellationToken);

    void Add(Post post);

    void Add(Attachment attachment);

    void Remove(Attachment attachment);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
