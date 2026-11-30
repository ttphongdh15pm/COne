using COne.Application.Authorization;
using COne.Application.Content;
using COne.Application.Notifications;
using COne.Domain.Communities;
using COne.Domain.Posts;

namespace COne.Application.Posts;

public enum PostStatusCode
{
    Ok = 0,
    NotFound = 1,
    Forbidden = 2,
    Invalid = 3,
    Conflict = 4,
}

public sealed record PostOutcome(PostStatusCode Status, Post? Post = null, string? RemovedKey = null);

/// <summary>
/// Announcements (FR-20, CT-030). The endpoint filter checks the permission named on the route; this service adds what
/// depends on the post itself: drafts belong to their author, others need EditAnyPost/DeleteAnyPost, posting needs
/// CreatePost in the post's channel (so the channel's "members can post" flag counts), archived channels take no posts.
/// </summary>
public sealed class PostService(
    IPostRepository posts, IRichText richText, CommunityAuthorizer authorizer, IPostNotifier notifier, TimeProvider timeProvider,
    IPostNotificationScheduler announcements)
{
    public const int MaxPageSize = 50;

    public async Task<PostOutcome> CreateDraftAsync(
        CurrentUser user, Guid communityId, Guid channelId, string title, string? bodyHtml, CancellationToken cancellationToken,
        bool requiresReadConfirmation = false, Importance importance = Importance.Normal)
    {
        ArgumentNullException.ThrowIfNull(user);
        var channel = await posts.FindChannelAsync(communityId, channelId, cancellationToken).ConfigureAwait(false);
        if (channel is null)
        {
            return new PostOutcome(PostStatusCode.NotFound);
        }

        if (channel.IsArchived)
        {
            return new PostOutcome(PostStatusCode.Conflict);
        }

        if (!ValidTitle(title) || bodyHtml is { Length: > Post.MaxBodyLength })
        {
            return new PostOutcome(PostStatusCode.Invalid);
        }

        if (!await MayMarkAsync(user, communityId, channelId, importance, cancellationToken).ConfigureAwait(false))
        {
            return new PostOutcome(PostStatusCode.Forbidden);
        }

        var html = richText.Sanitize(bodyHtml, RichTextProfile.Full);
        var post = Post.CreateDraft(
            communityId, channelId, user.UserId, title, html, importance, requiresReadConfirmation, timeProvider.GetUtcNow(), richText.ToPlainText(html));
        posts.Add(post);
        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post);
    }

    /// <summary>Saves title and body; used by auto-save while drafting and for edits after publishing.</summary>
    /// <param name="requiresReadConfirmation">FR-23 option; null keeps the current setting.</param>
    public async Task<PostOutcome> UpdateAsync(
        CurrentUser user, Guid communityId, Guid postId, string title, string? bodyHtml, CancellationToken cancellationToken,
        bool? requiresReadConfirmation = null, Importance? importance = null)
    {
        var (status, post) = await FindEditableAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return new PostOutcome(status);
        }

        if (!ValidTitle(title) || bodyHtml is { Length: > Post.MaxBodyLength })
        {
            return new PostOutcome(PostStatusCode.Invalid);
        }

        // Keeping the level someone else chose is fine; changing it needs the right for the new level.
        if (importance is { } level && level != post.Importance
            && !await MayMarkAsync(user, communityId, post.ChannelId, level, cancellationToken).ConfigureAwait(false))
        {
            return new PostOutcome(PostStatusCode.Forbidden);
        }

        if (importance is { } changed && changed != post.Importance)
        {
            post.SetImportance(changed, timeProvider.GetUtcNow());
        }

        var html = richText.Sanitize(bodyHtml, RichTextProfile.Full);
        post.UpdateContent(title, html, richText.ToPlainText(html), timeProvider.GetUtcNow());
        if (requiresReadConfirmation is { } required)
        {
            post.SetReadConfirmationRequired(required, timeProvider.GetUtcNow());
        }

        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.UpdatedAsync(post, cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post);
    }

    /// <summary>FR-26: important needs MarkImportant (members only where they may post); urgent needs MarkUrgent (owners, moderators).</summary>
    private async Task<bool> MayMarkAsync(CurrentUser user, Guid communityId, Guid channelId, Importance importance, CancellationToken cancellationToken)
    {
        var permission = importance switch
        {
            Importance.Important => CommunityPermission.MarkImportant,
            Importance.Urgent => CommunityPermission.MarkUrgent,
            _ => (CommunityPermission?)null,
        };
        return permission is not { } needed
            || await authorizer.AuthorizeAsync(user, communityId, needed, channelId, cancellationToken).ConfigureAwait(false) == AuthorizationOutcome.Allowed;
    }

    /// <summary>Only the author publishes a draft, and only while allowed to post in its channel.</summary>
    public async Task<PostOutcome> PublishAsync(CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null || post.AuthorId != user.UserId)
        {
            return new PostOutcome(PostStatusCode.NotFound);
        }

        if (post.IsPublished)
        {
            return new PostOutcome(PostStatusCode.Conflict);
        }

        var channel = await posts.FindChannelAsync(communityId, post.ChannelId, cancellationToken).ConfigureAwait(false);
        if (channel is null || channel.IsArchived)
        {
            return new PostOutcome(PostStatusCode.Conflict);
        }

        if (await authorizer.AuthorizeAsync(user, communityId, CommunityPermission.CreatePost, post.ChannelId, cancellationToken).ConfigureAwait(false)
            != AuthorizationOutcome.Allowed)
        {
            return new PostOutcome(PostStatusCode.Forbidden);
        }

        post.Publish(timeProvider.GetUtcNow());
        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // The notifications are queued first: they must not depend on the realtime event, which is best effort.
        announcements.PostPublished(post.Id);
        await notifier.PublishedAsync(post, cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post);
    }

    /// <summary>Soft delete (TS-7.2): the author, or anyone with DeleteAnyPost for published posts.</summary>
    public async Task<PostOutcome> DeleteAsync(CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null || (!post.IsPublished && post.AuthorId != user.UserId))
        {
            return new PostOutcome(PostStatusCode.NotFound);
        }

        if (post.AuthorId != user.UserId
            && await authorizer.AuthorizeAsync(user, communityId, CommunityPermission.DeleteAnyPost, null, cancellationToken).ConfigureAwait(false)
            != AuthorizationOutcome.Allowed)
        {
            return new PostOutcome(PostStatusCode.Forbidden);
        }

        post.MarkDeleted(timeProvider.GetUtcNow());
        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.DeletedAsync(post, cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post);
    }

    public async Task<PostOutcome> AddAttachmentAsync(
        CurrentUser user, Guid communityId, Guid postId, string fileName, string contentType, long sizeBytes, string storageKey,
        CancellationToken cancellationToken)
    {
        var (status, post) = await FindEditableAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return new PostOutcome(status);
        }

        if ((await posts.ListAttachmentsAsync(postId, cancellationToken).ConfigureAwait(false)).Count >= Post.MaxAttachments)
        {
            return new PostOutcome(PostStatusCode.Conflict);
        }

        var now = timeProvider.GetUtcNow();
        posts.Add(Attachment.Create(postId, SafeFileName(fileName), contentType, sizeBytes, storageKey, now));
        post.MarkEdited(now);
        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.UpdatedAsync(post, cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post);
    }

    /// <summary>Returns the storage key of the removed file so the caller can delete it.</summary>
    public async Task<PostOutcome> RemoveAttachmentAsync(
        CurrentUser user, Guid communityId, Guid postId, Guid attachmentId, CancellationToken cancellationToken)
    {
        var (status, post) = await FindEditableAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return new PostOutcome(status);
        }

        var attachment = (await posts.ListAttachmentsAsync(postId, cancellationToken).ConfigureAwait(false)).FirstOrDefault(a => a.Id == attachmentId);
        if (attachment is null)
        {
            return new PostOutcome(PostStatusCode.NotFound);
        }

        posts.Remove(attachment);
        post.MarkEdited(timeProvider.GetUtcNow());
        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.UpdatedAsync(post, cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post, attachment.StorageKey);
    }

    /// <summary>Sets (or clears, with null) the cover image. Returns the replaced file's key in <see cref="PostOutcome.RemovedKey"/>.</summary>
    public async Task<PostOutcome> SetCoverImageAsync(CurrentUser user, Guid communityId, Guid postId, string? key, CancellationToken cancellationToken)
    {
        var (status, post) = await FindEditableAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return new PostOutcome(status);
        }

        var previous = post.SetCoverImage(key, timeProvider.GetUtcNow());
        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.UpdatedAsync(post, cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post, previous != key ? previous : null);
    }

    /// <summary>A post as the user may see it: published posts for readers, drafts for their author only.</summary>
    public async Task<PostRow?> GetAsync(CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var row = await posts.FindRowAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (row is null || (!row.Post.IsPublished && row.Post.AuthorId != user.UserId))
        {
            return null;
        }

        // CT-100: a hidden post is seen by its author and the moderators only.
        return !row.Post.IsHidden || row.Post.AuthorId == user.UserId || await CanSeeHiddenAsync(user, communityId, cancellationToken).ConfigureAwait(false)
            ? row
            : null;
    }

    /// <summary>Moderators and owners (HandleReports) see posts and comments hidden by a moderator (CT-100).</summary>
    public async Task<bool> CanSeeHiddenAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken) =>
        await authorizer.AuthorizeAsync(user, communityId, CommunityPermission.HandleReports, null, cancellationToken).ConfigureAwait(false)
        == AuthorizationOutcome.Allowed;

    /// <summary>The feed, or with <paramref name="archive"/> the posts that expired (FR-21: hidden from the feed, still findable).</summary>
    public async Task<PostPage> ListAsync(
        CurrentUser user, Guid communityId, Guid? channelId, int page, int pageSize, CancellationToken cancellationToken, bool archive = false,
        bool importantOnly = false)
    {
        ArgumentNullException.ThrowIfNull(user);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var seeHidden = await CanSeeHiddenAsync(user, communityId, cancellationToken).ConfigureAwait(false);
        return await posts.ListPublishedAsync(
            communityId, channelId, archive, timeProvider.GetUtcNow(), (page - 1) * pageSize, pageSize, cancellationToken, importantOnly,
            user.UserId, seeHidden).ConfigureAwait(false);
    }

    /// <summary>CT-035: the home feed across the user's communities (see <see cref="IPostRepository.ListHomeAsync"/>).</summary>
    public Task<PostPage> ListHomeAsync(CurrentUser user, int page, int pageSize, bool importantOnly, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        return posts.ListHomeAsync(user.UserId, timeProvider.GetUtcNow(), (page - 1) * pageSize, pageSize, importantOnly, cancellationToken);
    }

    /// <summary>
    /// FR-21: the author plans when a draft goes out (needs SchedulePost and CreatePost in the channel), or moves the time of
    /// a scheduled post.
    /// </summary>
    public async Task<PostOutcome> ScheduleAsync(
        CurrentUser user, Guid communityId, Guid postId, DateTimeOffset publishAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null || post.AuthorId != user.UserId)
        {
            return new PostOutcome(PostStatusCode.NotFound);
        }

        var now = timeProvider.GetUtcNow();
        if (post.IsPublished)
        {
            return new PostOutcome(PostStatusCode.Conflict);
        }

        var channel = await posts.FindChannelAsync(communityId, post.ChannelId, cancellationToken).ConfigureAwait(false);
        if (channel is null || channel.IsArchived)
        {
            return new PostOutcome(PostStatusCode.Conflict);
        }

        foreach (var permission in new[] { CommunityPermission.SchedulePost, CommunityPermission.CreatePost })
        {
            if (await authorizer.AuthorizeAsync(user, communityId, permission, post.ChannelId, cancellationToken).ConfigureAwait(false)
                != AuthorizationOutcome.Allowed)
            {
                return new PostOutcome(PostStatusCode.Forbidden);
            }
        }

        if (publishAt <= now || (post.ExpiresAt is { } expiry && expiry <= publishAt))
        {
            return new PostOutcome(PostStatusCode.Invalid);
        }

        post.Schedule(publishAt.ToUniversalTime(), now);
        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post);
    }

    /// <summary>Cancels a schedule before the time comes; the post is a draft again.</summary>
    public async Task<PostOutcome> UnscheduleAsync(CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null || post.AuthorId != user.UserId)
        {
            return new PostOutcome(PostStatusCode.NotFound);
        }

        if (post.Status != PostStatus.Scheduled)
        {
            return new PostOutcome(PostStatusCode.Conflict);
        }

        post.Unschedule(timeProvider.GetUtcNow());
        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post);
    }

    /// <summary>FR-21: an end date after which the post leaves the feed (null = never). Whoever may edit the post sets it.</summary>
    public async Task<PostOutcome> SetExpiryAsync(
        CurrentUser user, Guid communityId, Guid postId, DateTimeOffset? expiresAt, CancellationToken cancellationToken)
    {
        var (status, post) = await FindEditableAsync(user, communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return new PostOutcome(status);
        }

        var now = timeProvider.GetUtcNow();
        var at = expiresAt?.ToUniversalTime();
        if (at is { } value && (value <= now || (post.Status == PostStatus.Scheduled && post.PublishAt is { } publishAt && value <= publishAt)))
        {
            return new PostOutcome(PostStatusCode.Invalid);
        }

        post.SetExpiry(at, now);
        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.UpdatedAsync(post, cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post);
    }

    /// <summary>FR-21: pin (at most three per channel) or unpin. The endpoint requires PinPost.</summary>
    public async Task<PostOutcome> SetPinnedAsync(Guid communityId, Guid postId, bool pinned, CancellationToken cancellationToken)
    {
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null || !post.IsPublished)
        {
            return new PostOutcome(PostStatusCode.NotFound);
        }

        var now = timeProvider.GetUtcNow();
        if (pinned && !post.IsPinned)
        {
            if (await posts.CountPinnedAsync(post.ChannelId, now, cancellationToken).ConfigureAwait(false) >= Post.MaxPinnedPerChannel)
            {
                return new PostOutcome(PostStatusCode.Conflict);
            }

            post.Pin(now);
        }
        else if (!pinned)
        {
            post.Unpin(now);
        }

        await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await notifier.UpdatedAsync(post, cancellationToken).ConfigureAwait(false);
        return new PostOutcome(PostStatusCode.Ok, post);
    }

    /// <summary>Publishes scheduled posts whose time has come (run every minute by the Worker). Returns how many.</summary>
    public async Task<int> PublishDueAsync(CancellationToken cancellationToken)
    {
        const int batch = 100;
        var published = 0;
        while (true)
        {
            var now = timeProvider.GetUtcNow();
            var due = await posts.ListDueAsync(now, batch, cancellationToken).ConfigureAwait(false);
            foreach (var post in due)
            {
                post.PublishScheduled(now);
            }

            // One save per batch. Should two runs overlap, the same post only gets the same status twice and one
            // extra realtime event; readers see it once either way.
            await posts.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            foreach (var post in due)
            {
                announcements.PostPublished(post.Id);
            }

            foreach (var post in due)
            {
                await notifier.PublishedAsync(post, cancellationToken).ConfigureAwait(false);
            }

            published += due.Count;
            if (due.Count < batch)
            {
                return published;
            }
        }
    }

    public Task<IReadOnlyList<PostRow>> ListDraftsAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return posts.ListDraftsAsync(communityId, user.UserId, cancellationToken);
    }

    /// <summary>Whether the user may change this post (shown as an "Edit" button).</summary>
    public async Task<bool> CanEditAsync(CurrentUser user, Post post, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(post);
        return post.AuthorId == user.UserId
               || (post.IsPublished && await CanEditAnyAsync(user, post.CommunityId, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>EditAnyPost in the community; checked once per feed page instead of once per post.</summary>
    public async Task<bool> CanEditAnyAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken) =>
        await authorizer.AuthorizeAsync(user, communityId, CommunityPermission.EditAnyPost, null, cancellationToken).ConfigureAwait(false)
        == AuthorizationOutcome.Allowed;

    private async Task<(PostStatusCode Status, Post? Post)> FindEditableAsync(
        CurrentUser user, Guid communityId, Guid postId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var post = await posts.FindAsync(communityId, postId, cancellationToken).ConfigureAwait(false);

        // Someone else's draft does not exist as far as this user is concerned.
        if (post is null || (!post.IsPublished && post.AuthorId != user.UserId))
        {
            return (PostStatusCode.NotFound, null);
        }

        return await CanEditAsync(user, post, cancellationToken).ConfigureAwait(false) ? (PostStatusCode.Ok, post) : (PostStatusCode.Forbidden, null);
    }

    private static bool ValidTitle(string? title) => !string.IsNullOrWhiteSpace(title) && title.Trim().Length <= Post.MaxTitleLength;

    private static string SafeFileName(string fileName)
    {
        var name = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/')).Trim();
        if (name.Length == 0)
        {
            return "file";
        }

        return name.Length > Attachment.MaxFileNameLength ? name[^Attachment.MaxFileNameLength..] : name;
    }
}
