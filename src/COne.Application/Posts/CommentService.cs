using COne.Application.Authorization;
using COne.Application.Content;
using COne.Domain.Communities;
using COne.Domain.Notifications;
using COne.Domain.Posts;

namespace COne.Application.Posts;

/// <summary>A top-level comment and its replies. A deleted comment stays as a placeholder while it has replies.</summary>
public sealed record CommentThread(CommentRow Comment, IReadOnlyList<CommentRow> Replies);

/// <param name="Threads">Oldest first.</param>
/// <param name="CanComment">The user may write now (Comment permission and comments turned on).</param>
/// <param name="CanModerate">The user may delete anyone's comment.</param>
/// <param name="CanToggle">The user may turn comments on or off for the post.</param>
/// <param name="CanSeeHidden">The user handles reports (CT-100): hidden comments are shown to them, labelled.</param>
public sealed record CommentList(
    Post Post, IReadOnlyList<CommentThread> Threads, bool CanComment, bool CanModerate, bool CanToggle, bool CanSeeHidden = false)
{
    /// <summary>
    /// CT-100: a comment hidden by a moderator counts as deleted for everyone but its author and the moderators, so a
    /// hidden comment with replies stays as a placeholder.
    /// </summary>
    public bool IsConcealed(Comment comment, Guid userId)
    {
        ArgumentNullException.ThrowIfNull(comment);
        return comment.IsHidden && !CanSeeHidden && comment.AuthorId != userId;
    }
}

public sealed record CommentOutcome(PostStatusCode Status, Comment? Comment = null);

/// <summary>Comments with one level of replies and @mentions (CT-070, FR-50).</summary>
public sealed class CommentService(
    IPostRepository posts, ICommentRepository comments, IRichText richText, CommunityAuthorizer authorizer, IPostNotifier notifier,
    TimeProvider timeProvider)
{
    public const string MentionNotificationType = "comment.mention";
    public const string PostTarget = "post";

    public async Task<(PostStatusCode Status, CommentList? List)> ListAsync(
        CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await FindVisibleAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return (PostStatusCode.NotFound, null);
        }

        var canSeeHidden = await authorizer.CanSeeHiddenAsync(user, communityId, cancellationToken).ConfigureAwait(false);

        var visibility = new CommentList(post, [], false, false, false, canSeeHidden);
        bool Gone(Comment comment) => comment.IsDeleted || visibility.IsConcealed(comment, user.UserId);

        var rows = await comments.ListAsync(postId, cancellationToken).ConfigureAwait(false);
        var replies = rows.Where(r => r.Comment.ParentId is not null && !Gone(r.Comment)).ToLookup(r => r.Comment.ParentId);
        var threads = rows
            .Where(r => r.Comment.ParentId is null && (!Gone(r.Comment) || replies[r.Comment.Id].Any()))
            .Select(r => new CommentThread(r, [.. replies[r.Comment.Id]]))
            .ToList();
        var canModerate = await AllowedAsync(user, communityId, CommunityPermission.DeleteAnyComment, cancellationToken).ConfigureAwait(false);
        var canComment = !post.CommentsDisabled && await AllowedAsync(user, communityId, CommunityPermission.Comment, cancellationToken).ConfigureAwait(false);
        var canToggle = await CanToggleAsync(user, post, cancellationToken).ConfigureAwait(false);
        return (PostStatusCode.Ok, visibility with { Threads = threads, CanComment = canComment, CanModerate = canModerate, CanToggle = canToggle });
    }

    /// <summary>Conflict when comments are turned off; Invalid when the text is empty or too long.</summary>
    public async Task<CommentOutcome> CreateAsync(
        CurrentUser user, Guid communityId, Guid postId, Guid? parentId, string? bodyHtml, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await FindVisibleAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return new CommentOutcome(PostStatusCode.NotFound);
        }

        if (post.CommentsDisabled)
        {
            return new CommentOutcome(PostStatusCode.Conflict);
        }

        Comment? parent = null;
        if (parentId is { } id
            && ((parent = await comments.FindAsync(postId, id, cancellationToken).ConfigureAwait(false)) is null
                || !await authorizer.CanSeeAsync(user, communityId, parent, cancellationToken).ConfigureAwait(false)))
        {
            return new CommentOutcome(PostStatusCode.NotFound);
        }

        var now = timeProvider.GetUtcNow();
        var (html, mentioned) = await CleanAsync(communityId, bodyHtml, now, cancellationToken).ConfigureAwait(false);
        if (html is null)
        {
            return new CommentOutcome(PostStatusCode.Invalid);
        }

        var comment = Comment.Create(postId, parent, user.UserId, html, now);
        comments.Add(comment);

        // CT-100: no mentions out of hidden content; most of those mentioned could not open it.
        if (!post.IsHidden && parent is not { IsHidden: true })
        {
            Notify(post, mentioned.Where(u => u != user.UserId), now);
        }

        await comments.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.CommentsChangedAsync(post, cancellationToken).ConfigureAwait(false);
        return new CommentOutcome(PostStatusCode.Ok, comment);
    }

    /// <summary>Only the author edits. People mentioned for the first time are notified; earlier ones are not again.</summary>
    public async Task<CommentOutcome> UpdateAsync(
        CurrentUser user, Guid communityId, Guid postId, Guid commentId, string? bodyHtml, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await FindVisibleAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        var comment = post is null ? null : await comments.FindAsync(postId, commentId, cancellationToken).ConfigureAwait(false);
        if (post is null || comment is null)
        {
            return new CommentOutcome(PostStatusCode.NotFound);
        }

        if (comment.AuthorId != user.UserId)
        {
            return new CommentOutcome(PostStatusCode.Forbidden);
        }

        var now = timeProvider.GetUtcNow();
        var before = richText.FindMentions(comment.BodyHtml).ToHashSet();
        var (html, mentioned) = await CleanAsync(communityId, bodyHtml, now, cancellationToken).ConfigureAwait(false);
        if (html is null)
        {
            return new CommentOutcome(PostStatusCode.Invalid);
        }

        comment.Edit(html, now);
        if (!post.IsHidden && !comment.IsHidden)
        {
            Notify(post, mentioned.Where(u => u != user.UserId && !before.Contains(u)), now);
        }

        await comments.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.CommentsChangedAsync(post, cancellationToken).ConfigureAwait(false);
        return new CommentOutcome(PostStatusCode.Ok, comment);
    }

    /// <summary>The author, or anyone with DeleteAnyComment (moderators, owners). Soft delete (TS-7.2).</summary>
    public async Task<PostStatusCode> DeleteAsync(CurrentUser user, Guid communityId, Guid postId, Guid commentId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await FindVisibleAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        var comment = post is null ? null : await comments.FindAsync(postId, commentId, cancellationToken).ConfigureAwait(false);
        if (post is null || comment is null || !await authorizer.CanSeeAsync(user, communityId, comment, cancellationToken).ConfigureAwait(false))
        {
            return PostStatusCode.NotFound;
        }

        if (comment.AuthorId != user.UserId
            && !await AllowedAsync(user, communityId, CommunityPermission.DeleteAnyComment, cancellationToken).ConfigureAwait(false))
        {
            return PostStatusCode.Forbidden;
        }

        comment.MarkDeleted(timeProvider.GetUtcNow());
        await comments.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.CommentsChangedAsync(post, cancellationToken).ConfigureAwait(false);
        return PostStatusCode.Ok;
    }

    /// <summary>The post's author (or anyone with EditAnyPost) turns comments off or on again. Existing comments stay.</summary>
    public async Task<(PostStatusCode Status, Post? Post)> SetEnabledAsync(
        CurrentUser user, Guid communityId, Guid postId, bool enabled, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await FindVisibleAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return (PostStatusCode.NotFound, null);
        }

        if (!await CanToggleAsync(user, post, cancellationToken).ConfigureAwait(false))
        {
            return (PostStatusCode.Forbidden, null);
        }

        post.SetCommentsDisabled(!enabled, timeProvider.GetUtcNow());
        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.CommentsChangedAsync(post, cancellationToken).ConfigureAwait(false);
        return (PostStatusCode.Ok, post);
    }

    // Published, and not hidden from this user (CT-100).
    private async Task<Post?> FindVisibleAsync(CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        return post is { IsPublished: true } && await authorizer.CanSeeAsync(user, post, cancellationToken).ConfigureAwait(false) ? post : null;
    }

    /// <summary>Cleans with the comment profile and resolves mentions against current members; null html when empty or too long.</summary>
    private async Task<(string? Html, IReadOnlyList<Guid> Mentioned)> CleanAsync(
        Guid communityId, string? bodyHtml, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (bodyHtml is not { Length: > 0 and <= Comment.MaxBodyLength * 2 })
        {
            return (null, []);
        }

        var html = richText.Sanitize(bodyHtml, RichTextProfile.Comment);
        var ids = richText.FindMentions(html);
        var members = ids.Count == 0
            ? new Dictionary<Guid, string>()
            : await comments.FindMemberNamesAsync(communityId, ids, now, cancellationToken).ConfigureAwait(false);
        html = richText.ApplyMentions(html, members);
        if (html.Length == 0 || html.Length > Comment.MaxBodyLength || string.IsNullOrWhiteSpace(richText.ToPlainText(html)))
        {
            return (null, []);
        }

        return (html, [.. ids.Where(members.ContainsKey)]);
    }

    private void Notify(Post post, IEnumerable<Guid> userIds, DateTimeOffset now)
    {
        foreach (var userId in userIds.Distinct())
        {
            comments.Add(Notification.Create(userId, MentionNotificationType, post.Title, PostTarget, post.Id, now));
        }
    }

    private async Task<bool> CanToggleAsync(CurrentUser user, Post post, CancellationToken cancellationToken) =>
        post.AuthorId == user.UserId || await AllowedAsync(user, post.CommunityId, CommunityPermission.EditAnyPost, cancellationToken).ConfigureAwait(false);

    private async Task<bool> AllowedAsync(CurrentUser user, Guid communityId, CommunityPermission permission, CancellationToken cancellationToken) =>
        await authorizer.AuthorizeAsync(user, communityId, permission, null, cancellationToken).ConfigureAwait(false) == AuthorizationOutcome.Allowed;
}
