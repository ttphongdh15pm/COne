using COne.Application.Authorization;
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

    void Add(ContentReport report);

    /// <summary>Tracked.</summary>
    Task<IReadOnlyList<ContentReport>> ListOpenAsync(Guid communityId, ReportTarget targetType, Guid targetId, CancellationToken cancellationToken);

    /// <summary>Oldest first: the item reported first comes first.</summary>
    Task<IReadOnlyList<ReportQueueItem>> ListQueueAsync(Guid communityId, CancellationToken cancellationToken);

    /// <summary>How many items wait in the queue.</summary>
    Task<int> CountQueueAsync(Guid communityId, CancellationToken cancellationToken);

    void AddNotification(Notification notification);

    Task SaveChangesAsync(CancellationToken cancellationToken);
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

    public const string PostTarget = "post";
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

        moderation.Add(ContentReport.Create(communityId, targetType, target.Value.Id, postId, user.UserId, reason, note, timeProvider.GetUtcNow()));
        await moderation.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ModerationStatus.Ok;
    }

    /// <summary>Null when the user may not handle reports.</summary>
    public async Task<IReadOnlyList<ReportQueueItem>?> ListQueueAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken) =>
        await CanModerateAsync(user, communityId, cancellationToken).ConfigureAwait(false)
            ? await moderation.ListQueueAsync(communityId, cancellationToken).ConfigureAwait(false)
            : null;

    public async Task<int?> CountQueueAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken) =>
        await CanModerateAsync(user, communityId, cancellationToken).ConfigureAwait(false)
            ? await moderation.CountQueueAsync(communityId, cancellationToken).ConfigureAwait(false)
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

        var target = await FindTargetAsync(communityId, targetType, postId, commentId, cancellationToken).ConfigureAwait(false);
        var reports = await moderation.ListOpenAsync(communityId, targetType, commentId ?? postId, cancellationToken).ConfigureAwait(false);
        if (target is null || reports.Count == 0)
        {
            return ModerationStatus.NotFound;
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
                await HideAsync(user, communityId, targetType, postId, commentId, hide: true, cancellationToken).ConfigureAwait(false);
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
        foreach (var reporter in reports.Select(r => r.ReporterId).Distinct())
        {
            moderation.AddNotification(Notification.Create(
                reporter,
                outcome == ModerationOutcome.Kept ? ModerationNotificationTypes.Kept : ModerationNotificationTypes.ActionTaken,
                target.Value.Title,
                ModerationNotificationTypes.PostTarget,
                postId,
                now));
        }

        if (message is not null)
        {
            moderation.AddNotification(Notification.Create(
                target.Value.AuthorId, ModerationNotificationTypes.Warning, target.Value.Title, ModerationNotificationTypes.PostTarget, postId, now,
                context: message));
        }

        await moderation.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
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

        var found = await HideAsync(user, communityId, targetType, postId, commentId, hidden, cancellationToken).ConfigureAwait(false);
        if (!found)
        {
            return ModerationStatus.NotFound;
        }

        await moderation.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ModerationStatus.Ok;
    }

    /// <summary>Moderators and owners (HandleReports): they handle the queue and see hidden items.</summary>
    public async Task<bool> CanModerateAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken) =>
        await authorizer.AuthorizeAsync(user, communityId, CommunityPermission.HandleReports, null, cancellationToken).ConfigureAwait(false)
        == AuthorizationOutcome.Allowed;

    // Changes the tracked entity; the caller saves. Feeds reload when a post changes.
    private async Task<bool> HideAsync(
        CurrentUser user, Guid communityId, ReportTarget targetType, Guid postId, Guid? commentId, bool hide, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (targetType == ReportTarget.Post)
        {
            var post = await moderation.FindPostAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
            if (post is null)
            {
                return false;
            }

            if (hide)
            {
                post.Hide(user.UserId, now);
            }
            else
            {
                post.Unhide();
            }

            await moderation.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await notifier.UpdatedAsync(post, cancellationToken).ConfigureAwait(false);
            return true;
        }

        if (commentId is not { } id)
        {
            return false;
        }

        var comment = await moderation.FindCommentAsync(communityId, postId, id, cancellationToken).ConfigureAwait(false);
        if (comment is null)
        {
            return false;
        }

        if (hide)
        {
            comment.Hide(user.UserId, now);
        }
        else
        {
            comment.Unhide();
        }

        await moderation.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (await moderation.FindPostAsync(communityId, postId, cancellationToken).ConfigureAwait(false) is { } parent)
        {
            await notifier.CommentsChangedAsync(parent, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    private readonly record struct Target(Guid Id, Guid AuthorId, string Title, bool IsHidden);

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
            return new Target(post.Id, post.AuthorId, post.Title, post.IsHidden);
        }

        if (commentId is not { } id
            || await moderation.FindCommentAsync(communityId, postId, id, cancellationToken).ConfigureAwait(false) is not { IsDeleted: false } comment)
        {
            return null;
        }

        return new Target(comment.Id, comment.AuthorId, post.Title, comment.IsHidden || post.IsHidden);
    }
}
