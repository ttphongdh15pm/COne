namespace COne.Contracts.Posts;

/// <summary>The realtime feed hub of the Api (CT-030): clients join a community and receive <see cref="FeedEvent"/>s.</summary>
public static class FeedHubContract
{
    public const string Path = "/hubs/feed";

    /// <summary>Hub method: JoinCommunity(Guid communityId). Fails when the user may not read the community's posts.</summary>
    public const string JoinCommunity = "JoinCommunity";

    public const string LeaveCommunity = "LeaveCommunity";

    /// <summary>Client method receiving a <see cref="FeedEvent"/>.</summary>
    public const string PostEvent = "PostEvent";

    /// <summary>
    /// Client method receiving a <c>COne.Contracts.Notifications.NotificationEvent</c> (CT-080). Every connection gets
    /// its own user's notifications without joining anything.
    /// </summary>
    public const string Notification = "Notification";
}

public static class FeedEventKinds
{
    public const string Published = "Published";
    public const string Updated = "Updated";
    public const string Deleted = "Deleted";

    /// <summary>Comments of the post changed, or comments were turned on or off (CT-070); the feed itself is unchanged.</summary>
    public const string Comments = "Comments";

    /// <summary>Reactions on the post changed (CT-071); only the reaction counts need refreshing.</summary>
    public const string Reactions = "Reactions";
}

/// <summary>Something changed in a community's feed; clients fetch the post again (events carry no content).</summary>
public sealed record FeedEvent(string Kind, Guid CommunityId, Guid ChannelId, Guid PostId);
