using COne.Application.Authorization;
using COne.Domain.Communities;
using COne.Domain.Posts;

namespace COne.Application.Posts;

public sealed record ReactionOutcome(PostStatusCode Status, IReadOnlyList<ReactionSummary>? Reactions = null);

/// <summary>Emoji reactions on published posts and their comments (CT-071, FR-50, FR-52).</summary>
public sealed class ReactionService(
    IPostRepository posts, ICommentRepository comments, IReactionRepository reactions, CommunityAuthorizer authorizer, IPostNotifier notifier,
    TimeProvider timeProvider)
{
    /// <summary>Names shown when hovering a reaction; the count tells how many more there are.</summary>
    public const int PeopleShown = 20;

    /// <summary>
    /// Adds the emoji, or removes it when the user already reacted with it. Invalid when it is not a single emoji;
    /// Conflict when the user already left <see cref="Reaction.MaxPerUserAndTarget"/> different emoji.
    /// </summary>
    public async Task<ReactionOutcome> ToggleAsync(
        CurrentUser user, Guid communityId, Guid postId, Guid? commentId, string? emoji, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        // CT-100: hidden posts and comments are not there for those who may not see them.
        if (post is not { IsPublished: true } || !await authorizer.CanSeeAsync(user, post, cancellationToken).ConfigureAwait(false))
        {
            return new ReactionOutcome(PostStatusCode.NotFound);
        }

        if (commentId is { } id
            && (await comments.FindAsync(postId, id, cancellationToken).ConfigureAwait(false) is not { } target
                || !await authorizer.CanSeeAsync(user, communityId, target, cancellationToken).ConfigureAwait(false)))
        {
            return new ReactionOutcome(PostStatusCode.NotFound);
        }

        if (!EmojiText.IsSingleEmoji(emoji) || emoji is null)
        {
            return new ReactionOutcome(PostStatusCode.Invalid);
        }

        var (type, targetId) = commentId is { } comment ? (ReactionTarget.Comment, comment) : (ReactionTarget.Post, postId);
        var existing = await reactions.FindAsync(type, targetId, user.UserId, emoji, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            reactions.Remove(existing);
        }
        else if (await reactions.CountByUserAsync(type, targetId, user.UserId, cancellationToken).ConfigureAwait(false) >= Reaction.MaxPerUserAndTarget)
        {
            return new ReactionOutcome(PostStatusCode.Conflict);
        }
        else
        {
            reactions.Add(Reaction.Create(type, targetId, user.UserId, emoji, timeProvider.GetUtcNow()));
        }

        await reactions.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await (commentId is null ? notifier.ReactionsChangedAsync(post, cancellationToken) : notifier.CommentsChangedAsync(post, cancellationToken))
            .ConfigureAwait(false);
        var summary = await reactions.SummarizeAsync(type, [targetId], user.UserId, PeopleShown, cancellationToken).ConfigureAwait(false);
        return new ReactionOutcome(PostStatusCode.Ok, summary.GetValueOrDefault(targetId) ?? []);
    }

    public Task<IReadOnlyDictionary<Guid, IReadOnlyList<ReactionSummary>>> SummarizeAsync(
        CurrentUser user, ReactionTarget targetType, IReadOnlyCollection<Guid> targetIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return reactions.SummarizeAsync(targetType, targetIds, user.UserId, PeopleShown, cancellationToken);
    }

    public async Task<bool> CanReactAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken) =>
        await authorizer.AuthorizeAsync(user, communityId, CommunityPermission.React, null, cancellationToken).ConfigureAwait(false) == AuthorizationOutcome.Allowed;
}
