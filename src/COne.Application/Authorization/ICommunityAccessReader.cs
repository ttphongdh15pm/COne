using COne.Domain.Communities;

namespace COne.Application.Authorization;

/// <summary>What a permission check needs to know about a community, a user's membership and a channel.</summary>
public sealed record CommunityAccess(
    CommunityVisibility Visibility,
    MembershipRole? Role,
    DateTimeOffset? MembershipExpiresAt,
    bool ChannelAllowsMembersToPost);

/// <summary>Port implemented in Infrastructure.</summary>
public interface ICommunityAccessReader
{
    /// <summary>Null when the community does not exist, or the channel is not part of it.</summary>
    Task<CommunityAccess?> GetAsync(Guid userId, Guid communityId, Guid? channelId, CancellationToken cancellationToken);
}
