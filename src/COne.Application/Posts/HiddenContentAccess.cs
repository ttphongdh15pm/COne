using COne.Application.Authorization;
using COne.Domain.Communities;
using COne.Domain.Posts;

namespace COne.Application.Posts;

/// <summary>
/// CT-100: who sees a post or comment hidden by a moderator: its author and those with HandleReports. Every read and
/// write path that names a post or comment goes through these checks, so a hidden item answers 404 to everyone else.
/// </summary>
public static class HiddenContentAccess
{
    public static async Task<bool> CanSeeHiddenAsync(
        this CommunityAuthorizer authorizer, CurrentUser user, Guid communityId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(authorizer);
        return await authorizer.AuthorizeAsync(user, communityId, CommunityPermission.HandleReports, null, cancellationToken).ConfigureAwait(false)
            == AuthorizationOutcome.Allowed;
    }

    public static async Task<bool> CanSeeAsync(this CommunityAuthorizer authorizer, CurrentUser user, Post post, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(post);
        return !post.IsHidden || post.AuthorId == user.UserId
            || await authorizer.CanSeeHiddenAsync(user, post.CommunityId, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<bool> CanSeeAsync(
        this CommunityAuthorizer authorizer, CurrentUser user, Guid communityId, Comment comment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(comment);
        return !comment.IsHidden || comment.AuthorId == user.UserId
            || await authorizer.CanSeeHiddenAsync(user, communityId, cancellationToken).ConfigureAwait(false);
    }
}
