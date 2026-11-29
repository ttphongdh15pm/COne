using COne.Api.Authorization;
using COne.Application.Authorization;
using COne.Application.Posts;
using COne.Contracts.Posts;
using COne.Domain.Communities;
using COne.Domain.Posts;
using COne.Infrastructure.Realtime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace COne.Api.Realtime;

/// <summary>
/// Realtime feed (CT-030). A client joins the communities it shows; joining checks ReadPosts like the REST endpoints.
/// Events only say what changed; clients reload through the Api, which checks permissions again.
/// Every connection also joins its user's own group and receives that user's new notifications (CT-080).
/// </summary>
[Authorize]
public sealed class FeedHub(CurrentUserResolver users, CommunityAuthorizer authorizer) : Hub
{
    public static string Group(Guid communityId) => $"community:{communityId:N}";

    public static string UserGroup(Guid userId) => $"user:{userId:N}";

    public override async Task OnConnectedAsync()
    {
        var user = await users.ResolveAsync(Context.User ?? new(), Context.ConnectionAborted);
        if (user is not null)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(user.UserId), Context.ConnectionAborted);
        }

        await base.OnConnectedAsync();
    }

    public async Task JoinCommunity(Guid communityId)
    {
        var user = await users.ResolveAsync(Context.User ?? new(), Context.ConnectionAborted)
                   ?? throw new HubException("Your account may not use this application.");
        var outcome = await authorizer.AuthorizeAsync(user, communityId, CommunityPermission.ReadPosts, null, Context.ConnectionAborted);
        if (outcome != AuthorizationOutcome.Allowed)
        {
            throw new HubException("You cannot follow this community.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, Group(communityId), Context.ConnectionAborted);
    }

    public Task LeaveCommunity(Guid communityId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(communityId), Context.ConnectionAborted);
}

/// <summary>Sends feed events to everyone who joined the post's community.</summary>
/// <summary>
/// Best effort: the change is already saved, so a hub failure (for example the backplane being down) is logged and
/// never fails the request (CT-080).
/// </summary>
public sealed partial class HubPostNotifier(IHubContext<FeedHub> hub, ILogger<HubPostNotifier> logger) : IPostNotifier
{
    public Task PublishedAsync(Post post, CancellationToken cancellationToken) => SendAsync(FeedEventKinds.Published, post, cancellationToken);

    public Task UpdatedAsync(Post post, CancellationToken cancellationToken) =>
        post.IsPublished ? SendAsync(FeedEventKinds.Updated, post, cancellationToken) : Task.CompletedTask;

    public Task DeletedAsync(Post post, CancellationToken cancellationToken) =>
        post.IsPublished ? SendAsync(FeedEventKinds.Deleted, post, cancellationToken) : Task.CompletedTask;

    public Task CommentsChangedAsync(Post post, CancellationToken cancellationToken) => SendAsync(FeedEventKinds.Comments, post, cancellationToken);

    public Task ReactionsChangedAsync(Post post, CancellationToken cancellationToken) => SendAsync(FeedEventKinds.Reactions, post, cancellationToken);

    private async Task SendAsync(string kind, Post post, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(post);
        try
        {
            await hub.Clients.Group(FeedHub.Group(post.CommunityId))
                .SendAsync(FeedHubContract.PostEvent, new FeedEvent(kind, post.CommunityId, post.ChannelId, post.Id), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogSendFailed(logger, kind, post.Id, exception.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not send the {Kind} event of post {PostId}: {Reason}")]
    private static partial void LogSendFailed(ILogger logger, string kind, Guid postId, string reason);
}

/// <summary>Forwards feed changes made by the Worker (scheduled publishing) to connected clients.</summary>
public sealed class HubFeedSignalHandler(IHubContext<FeedHub> hub) : IPostFeedSignalHandler
{
    public Task HandleAsync(PostFeedSignal signal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(signal);
        return hub.Clients.Group(FeedHub.Group(signal.CommunityId))
            .SendAsync(FeedHubContract.PostEvent, new FeedEvent(signal.Kind, signal.CommunityId, signal.ChannelId, signal.PostId), cancellationToken);
    }
}
