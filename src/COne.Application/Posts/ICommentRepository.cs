using COne.Domain.Notifications;
using COne.Domain.Posts;
using COne.Domain.Users;

namespace COne.Application.Posts;

/// <summary>A comment with its author. Deleted comments are listed only while they still have replies.</summary>
public sealed record CommentRow(Comment Comment, User Author);

/// <summary>Port for comments (CT-070).</summary>
public interface ICommentRepository
{
    /// <summary>Every comment of the post in posting order, including deleted ones (the caller decides what to show).</summary>
    Task<IReadOnlyList<CommentRow>> ListAsync(Guid postId, CancellationToken cancellationToken);

    /// <summary>Tracked; deleted comments are not found.</summary>
    Task<Comment?> FindAsync(Guid postId, Guid commentId, CancellationToken cancellationToken);

    /// <summary>Active members of the community among <paramref name="userIds"/>, with their names (who may be mentioned).</summary>
    Task<IReadOnlyDictionary<Guid, string>> FindMemberNamesAsync(
        Guid communityId, IReadOnlyCollection<Guid> userIds, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Comment comment);

    void Add(Notification notification);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
