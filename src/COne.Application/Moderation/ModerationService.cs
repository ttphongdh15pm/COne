using COne.Application.Authorization;
using COne.Application.Notifications;
using COne.Application.Posts;
using COne.Domain.Communities;
using COne.Domain.Moderation;
using COne.Domain.Notifications;
using COne.Domain.Posts;

namespace COne.Application.Moderation;

/// <summary>One reported post or comment in the moderators' queue, with all its open reports (CT-100).</summary>
public sealed record ReportQueueItem(
    ReportTarget TargetType,
    Guid TargetId,
    Guid PostId,
    string PostTitle,
    string? CommentText,
    Guid AuthorId,
    string AuthorName,
    bool IsHidden,
    IReadOnlyList<ContentReport> Reports);

/// <summary>Port implemented in Infrastructure (CT-100).</summary>
public interface IModerationRepository
{
    /// <summary>A published post of the community, or null.</summary>
    Task<Post?> FindPostAsync(Guid communityId, Guid postId, CancellationToken cancellationToken);

    /// <summary>A comment on a published post of the community, or null.</summary>
    Task<Comment?> FindCommentAsync(Guid communityId, Guid postId, Guid commentId, CancellationToken cancellationToken);

    Task<bool> HasOpenReportAsync(Guid reporterId, ReportTarget targetType, Guid targetId, CancellationToken cancellationToken);

    /// <summary>Adds and saves the report; false when the reporter already has an open report of the item (a concurrent duplicate).</summary>
    Task<bool> TryAddAsync(ContentReport report, CancellationToken cancellationToken);

    /// <summary>
    /// Tracked, and locked until the transaction ends: a second moderator resolving the same item waits, then finds
    /// nothing open.
    /// </summary>
    Task<IReadOnlyList<ContentReport>> LockOpenAsync(Guid communityId, ReportTarget targetType, Guid targetId, CancellationToken cancellationToken);

    /// <summary>Everything saved until <see cref="IModerationTransaction.CommitAsync"/> is undone when it is disposed without commit.</summary>
    Task<IModerationTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    /// <summary>Oldest first: the item reported first comes first. Items written by <paramref name="moderatorId"/> are left out.</summary>
    Task<IReadOnlyList<ReportQueueItem>> ListQueueAsync(Guid communityId, Guid moderatorId, CancellationToken cancellationToken);

    /// <summary>How many items wait in the queue of <paramref name="moderatorId"/>.</summary>
    Task<int> CountQueueAsync(Guid communityId, Guid moderatorId, CancellationToken cancellationToken);

    void AddNotification(Notification notification);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IModerationTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}

public enum ModerationStatus
{
    Ok = 0,
    NotFound = 1,
    Forbidden = 2,
    Invalid = 3,

    /// <summary>The user already reported it, or it is their own content.</summary>
    Conflict = 4,
}

/// <summary>What the moderator decides for a reported item; a warning can go with any of them.</summary>
public enum ModerationAction
{
    Keep = 0,
    Hide = 1,
    Delete = 2,
}

public static class ModerationNotificationTypes
{
    /// <summary>To each reporter: a moderator took action (which one is not said, the user's decision).</summary>
    public const string ActionTaken = "report.resolved.action";

    /// <summary>To each reporter: no rule was broken.</summary>
    public const string Kept = "report.resolved.kept";

    /// <summary>To the author: the moderator's warning, with the content's title.</summary>
    public const string Warning = "moderation.warning";
}

/// <summary>
/// FR-80, CT-100: members report posts and comments; moderators keep, hide or delete them, and may warn the author.
/// Reporters only learn whether action was taken; the author never learns who reported.
/// </summary>
public sealed class ModerationService(
    IModerationRepository moderation,
    CommunityAuthorizer authorizer,
    PostService postService,
    CommentService commentService,
    IPostNotifier notifier,
    TimeProvider timeProvider)
{
    public const int MaxWarningLength = Notification.MaxContextLength;

    public async Task<ModerationStatus> ReportAsync(
        CurrentUser user, Guid communityId, ReportTarget targetType, Guid postId, Guid? commentId, ReportReason reason, string? note,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!Enum.IsDefined(reason) || (note?.Trim().Length ?? 0) > ContentReport.MaxNoteLength
            || (reason == ReportReason.Other && string.IsNullOrWhiteSpace(note)))
        {
            return ModerationStatus.Invalid;
        }

        var target = await FindTargetAsync(communityId, targetType, postId, commentId, cancellationToken).ConfigureAwait(false);
        if (target is null)
        {
            return ModerationStatus.NotFound;
        }

        // Hidden items stay hidden from those who could not see them anyway.
        if (target.Value.IsHidden && target.Value.AuthorId != user.UserId && !await CanModerateAsync(user, communityId, cancellationToken).ConfigureAwait(false))
        {
            return ModerationStatus.NotFound;
        }

        if (target.Value.AuthorId == user.UserId
            || await moderation.HasOpenReportAsync(user.UserId, targetType, target.Value.Id, cancellationToken).ConfigureAwait(false))
        {
            return ModerationStatus.Conflict;
        }

        var report = ContentReport.Create(communityId, targetType, target.Value.Id, postId, user.UserId, reason, note, timeProvider.GetUtcNow());
        return await moderation.TryAddAsync(report, cancellationToken).ConfigureAwait(false) ? ModerationStatus.Ok : ModerationStatus.Conflict;
    }

    /// <summary>Null when the user may not handle reports.</summary>
    public async Task<IReadOnlyList<ReportQueueItem>?> ListQueueAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken) =>
        await CanModerateAsync(user, communityId, cancellationToken).ConfigureAwait(false)
            ? await moderation.ListQueueAsync(communityId, user.UserId, cancellationToken).ConfigureAwait(false)
            : null;

    public async Task<int?> CountQueueAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken) =>
        await CanModerateAsync(user, communityId, cancellationToken).ConfigureAwait(false)
            ? await moderation.CountQueueAsync(communityId, user.UserId, cancellationToken).ConfigureAwait(false)
            : null;

    /// <summary>Applies the decision, closes every open report of the item and tells the reporters (and the author if warned).</summary>
    public async Task<ModerationStatus> ResolveAsync(
        CurrentUser user, Guid communityId, ReportTarget targetType, Guid postId, Guid? commentId, ModerationAction action, string? warning,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var message = string.IsNullOrWhiteSpace(warning) ? null : warning.Trim();
        if (!Enum.IsDefined(action) || message?.Length > MaxWarningLength)
        {
            return ModerationStatus.Invalid;
        }

        if (!await CanModerateAsync(user, communityId, cancellationToken).ConfigureAwait(false))
        {
            return ModerationStatus.Forbidden;
        }

        // One transaction: the reports are locked first, so two moderators deciding at once cannot both act and notify.
        Post post;
        await using (var transaction = await moderation.BeginTransactionAsync(cancellationToken).ConfigureAwait(false))
        {
            var reports = await moderation.LockOpenAsync(communityId, targetType, commentId ?? postId, cancellationToken).ConfigureAwait(false);
            var target = reports.Count == 0 ? null : await FindTargetAsync(communityId, targetType, postId, commentId, cancellationToken).ConfigureAwait(false);
            if (target is null)
            {
                return ModerationStatus.NotFound;
            }

            // The user's decision: nobody handles reports about their own content; another moderator or owner does.
            if (target.Value.AuthorId == user.UserId)
            {
                return ModerationStatus.Forbidden;
            }

            var now = timeProvider.GetUtcNow();
            var outcome = action switch
            {
                ModerationAction.Hide => ModerationOutcome.Hidden,
                ModerationAction.Delete => ModerationOutcome.Deleted,
                _ => message is null ? ModerationOutcome.Kept : ModerationOutcome.Warned,
            };

            switch (action)
            {
                case ModerationAction.Hide:
                    await ApplyHiddenAsync(user, communityId, targetType, postId, commentId, hide: true, cancellationToken).ConfigureAwait(false);
                    break;
                case ModerationAction.Delete:
                    // The existing soft delete: files, feeds and threads behave as for any other deletion.
                    var deleted = targetType == ReportTarget.Post
                        ? (await postService.DeleteAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false)).Status
                        : await commentService.DeleteAsync(user, communityId, postId, target.Value.Id, cancellationToken).ConfigureAwait(false);
                    if (deleted != PostStatusCode.Ok)
                    {
                        return deleted == PostStatusCode.Forbidden ? ModerationStatus.Forbidden : ModerationStatus.NotFound;
                    }

                    break;
            }

            foreach (var report in reports)
            {
                report.Resolve(outcome, user.UserId, now);
            }

            // Each reporter once, even when they reported twice over time.
            var reported = reports[0];
            foreach (var reporter in reports.Select(r => r.ReporterId).Distinct())
            {
                moderation.AddNotification(Notification.Create(
                    reporter,
                    reported.ActionTaken ? ModerationNotificationTypes.ActionTaken : ModerationNotificationTypes.Kept,
                    target.Value.Title,
                    PostNotificationTypes.PostTarget,
                    postId,
                    now));
            }

            if (message is not null)
            {
                moderation.AddNotification(Notification.Create(
                    target.Value.AuthorId, ModerationNotificationTypes.Warning, target.Value.Title, PostNotificationTypes.PostTarget, postId, now,
                    context: message));
            }

            await moderation.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            post = target.Value.Post;
        }

        // Again after the commit: the delete's own event may have reached clients before it.
        await (action == ModerationAction.Delete && targetType == ReportTarget.Post
                ? notifier.DeletedAsync(post, cancellationToken)
                : PushHiddenAsync(targetType, action == ModerationAction.Keep ? null : post, cancellationToken))
            .ConfigureAwait(false);
        return ModerationStatus.Ok;
    }

    /// <summary>Moderators hide or show again a post or comment, with or without a report.</summary>
    public async Task<ModerationStatus> SetHiddenAsync(
        CurrentUser user, Guid communityId, ReportTarget targetType, Guid postId, Guid? commentId, bool hidden, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!await CanModerateAsync(user, communityId, cancellationToken).ConfigureAwait(false))
        {
            return ModerationStatus.Forbidden;
        }

        var target = await FindTargetAsync(communityId, targetType, postId, commentId, cancellationToken).ConfigureAwait(false);
        if (target is null)
        {
            return ModerationStatus.NotFound;
        }

        // Nor do they hide or show again their own content.
        if (target.Value.AuthorId == user.UserId)
        {
            return ModerationStatus.Forbidden;
        }

        var changed = await ApplyHiddenAsync(user, communityId, targetType, postId, commentId, hidden, cancellationToken).ConfigureAwait(false);
        if (changed is null)
        {
            return ModerationStatus.NotFound;
        }

        await moderation.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await PushHiddenAsync(targetType, changed, cancellationToken).ConfigureAwait(false);
        return ModerationStatus.Ok;
    }

    /// <summary>Moderators and owners (HandleReports): they handle the queue and see hidden items.</summary>
    public async Task<bool> CanModerateAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken) =>
        await authorizer.AuthorizeAsync(user, communityId, CommunityPermission.HandleReports, null, cancellationToken).ConfigureAwait(false)
        == AuthorizationOutcome.Allowed;

    // Changes the tracked entity; the caller saves, then pushes. Returns the post (or the comment's post), or null when not found.
    private async Task<Post?> ApplyHiddenAsync(
        CurrentUser user, Guid communityId, ReportTarget targetType, Guid postId, Guid? commentId, bool hide, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var post = await moderation.FindPostAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return null;
        }

        if (targetType == ReportTarget.Post)
        {
            if (hide)
            {
                post.Hide(user.UserId, now);
            }
            else
            {
                post.Unhide();
            }

            return post;
        }

        if (commentId is not { } id || await moderation.FindCommentAsync(communityId, postId, id, cancellationToken).ConfigureAwait(false) is not { } comment)
        {
            return null;
        }

        if (hide)
        {
            comment.Hide(user.UserId, now);
        }
        else
        {
            comment.Unhide();
        }

        return post;
    }

    // After the save: feeds reload when a post changes, threads when a comment does.
    private async Task PushHiddenAsync(ReportTarget targetType, Post? changed, CancellationToken cancellationToken)
    {
        if (changed is null)
        {
            return;
        }

        await (targetType == ReportTarget.Post ? notifier.UpdatedAsync(changed, cancellationToken) : notifier.CommentsChangedAsync(changed, cancellationToken))
            .ConfigureAwait(false);
    }

    private readonly record struct Target(Guid Id, Guid AuthorId, string Title, bool IsHidden, Post Post);

    private async Task<Target?> FindTargetAsync(
        Guid communityId, ReportTarget targetType, Guid postId, Guid? commentId, CancellationToken cancellationToken)
    {
        var post = await moderation.FindPostAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return null;
        }

        if (targetType == ReportTarget.Post)
        {
            return new Target(post.Id, post.AuthorId, post.Title, post.IsHidden, post);
        }

        if (commentId is not { } id
            || await moderation.FindCommentAsync(communityId, postId, id, cancellationToken).ConfigureAwait(false) is not { IsDeleted: false } comment)
        {
            return null;
        }

        return new Target(comment.Id, comment.AuthorId, post.Title, comment.IsHidden || post.IsHidden, post);
    }
}
