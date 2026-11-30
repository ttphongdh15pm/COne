using COne.Application.Authorization;
using COne.Domain.Communities;
using COne.Domain.Notifications;
using COne.Domain.Posts;

namespace COne.Application.Posts;

public sealed record ReadStats(Post Post, IReadOnlyList<ReaderRow> Readers)
{
    public int Audience => Readers.Count;

    public int Viewed => Readers.Count(r => r.ViewedAt is not null);

    public int Confirmed => Readers.Count(r => r.ConfirmedAt is not null);

    public IEnumerable<ReaderRow> NotConfirmed => Readers.Where(r => r.ConfirmedAt is null);
}

public sealed record ReadStatsOutcome(PostStatusCode Status, ReadStats? Stats = null);

public sealed record ReminderOutcome(PostStatusCode Status, int Reminded = 0, DateTimeOffset? NextAllowedAt = null);

/// <summary>Who saw and who confirmed an announcement (FR-23, CT-032).</summary>
public sealed class ReadService(IPostRepository posts, IPostReadRepository reads, CommunityAuthorizer authorizer, TimeProvider timeProvider)
{
    public const string ReminderNotificationType = "post.read.reminder";
    public const string PostTarget = "post";

    /// <summary>Authors do not count as readers of their own posts.</summary>
    private Task RecordViewsAsync(CurrentUser user, IEnumerable<Post> shown, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(shown);
        var ids = shown.Where(p => p.IsPublished && p.AuthorId != user.UserId).Select(p => p.Id).ToList();
        return ids.Count == 0 ? Task.CompletedTask : reads.RecordViewsAsync(user.UserId, ids, timeProvider.GetUtcNow(), cancellationToken);
    }

    /// <summary>FR-23/FR-27: the reader opened the post. Only published posts of the community count.</summary>
    public async Task<PostStatusCode> RecordViewAsync(CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null || !post.IsPublished || !await authorizer.CanSeeAsync(user, post, cancellationToken).ConfigureAwait(false))
        {
            return PostStatusCode.NotFound;
        }

        await RecordViewsAsync(user, [post], cancellationToken).ConfigureAwait(false);
        return PostStatusCode.Ok;
    }

    public Task<int> CountUnreadImportantAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return reads.CountUnreadImportantAsync(communityId, user.UserId, timeProvider.GetUtcNow(), cancellationToken);
    }

    /// <summary>The unread badge of the home feed (CT-035, FR-27).</summary>
    public Task<int> CountUnreadImportantHomeAsync(CurrentUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return reads.CountUnreadImportantHomeAsync(user.UserId, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<IReadOnlySet<Guid>> ListConfirmedAsync(CurrentUser user, IReadOnlyCollection<Guid> postIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return reads.ListConfirmedAsync(user.UserId, postIds, cancellationToken);
    }

    /// <summary>"I have read this": once per reader; a second press changes nothing.</summary>
    public async Task<PostStatusCode> ConfirmAsync(CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null || !post.IsPublished || !await authorizer.CanSeeAsync(user, post, cancellationToken).ConfigureAwait(false))
        {
            return PostStatusCode.NotFound;
        }

        if (!post.RequiresReadConfirmation)
        {
            return PostStatusCode.Conflict;
        }

        var now = timeProvider.GetUtcNow();
        var read = await reads.FindAsync(postId, user.UserId, cancellationToken).ConfigureAwait(false);
        if (read is null)
        {
            read = PostRead.Create(postId, user.UserId, now);
            reads.Add(read);
        }

        read.Confirm(now);
        await reads.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return PostStatusCode.Ok;
    }

    /// <summary>The author, or anyone with ViewReadStatsAny, sees who has read and confirmed.</summary>
    public async Task<ReadStatsOutcome> GetStatsAsync(CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        var (status, post) = await FindForStatsAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return new ReadStatsOutcome(status);
        }

        var readers = await reads.ListAudienceAsync(communityId, postId, post.AuthorId, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return new ReadStatsOutcome(PostStatusCode.Ok, new ReadStats(post, readers));
    }

    /// <summary>FR-23: reminds everyone who has not confirmed, at most once every 24 hours (in-app notification).</summary>
    public async Task<ReminderOutcome> RemindAsync(CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        var (status, post) = await FindForStatsAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return new ReminderOutcome(status);
        }

        var now = timeProvider.GetUtcNow();
        if (!post.RequiresReadConfirmation)
        {
            return new ReminderOutcome(PostStatusCode.Invalid);
        }

        // CT-100: members cannot open a hidden post, so they are not reminded of it.
        if (post.IsHidden)
        {
            return new ReminderOutcome(PostStatusCode.Conflict);
        }

        if (post.NextReminderAllowedAt(now) is { } next)
        {
            return new ReminderOutcome(PostStatusCode.Conflict, NextAllowedAt: next);
        }

        var pending = (await reads.ListAudienceAsync(communityId, postId, post.AuthorId, now, cancellationToken).ConfigureAwait(false))
            .Where(r => r.ConfirmedAt is null)
            .ToList();
        foreach (var reader in pending)
        {
            reads.Add(Notification.Create(reader.User.Id, ReminderNotificationType, post.Title, PostTarget, post.Id, now));
        }

        post.MarkReminderSent(now);
        await reads.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new ReminderOutcome(PostStatusCode.Ok, pending.Count, post.NextReminderAllowedAt(now));
    }

    /// <summary>Whether the user sees read statistics of this post (the author, or ViewReadStatsAny).</summary>
    public async Task<bool> CanViewStatsAsync(CurrentUser user, Post post, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(post);
        return post.AuthorId == user.UserId || await CanViewAnyStatsAsync(user, post.CommunityId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> CanViewAnyStatsAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken) =>
        await authorizer.AuthorizeAsync(user, communityId, CommunityPermission.ViewReadStatsAny, null, cancellationToken).ConfigureAwait(false)
        == AuthorizationOutcome.Allowed;

    private async Task<(PostStatusCode Status, Post? Post)> FindForStatsAsync(
        CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null || !post.IsPublished || !await authorizer.CanSeeAsync(user, post, cancellationToken).ConfigureAwait(false))
        {
            return (PostStatusCode.NotFound, null);
        }

        return await CanViewStatsAsync(user, post, cancellationToken).ConfigureAwait(false) ? (PostStatusCode.Ok, post) : (PostStatusCode.Forbidden, null);
    }
}
