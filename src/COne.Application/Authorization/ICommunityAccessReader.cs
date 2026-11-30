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

    /// <summary>
    /// The same for several communities at once, without a channel (CT-035, the home feed). Communities that do not exist are
    /// missing from the result. The default asks one by one; Infrastructure answers in two queries.
    /// </summary>
    async Task<IReadOnlyDictionary<Guid, CommunityAccess>> GetManyAsync(
        Guid userId, IReadOnlyCollection<Guid> communityIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(communityIds);
        var result = new Dictionary<Guid, CommunityAccess>();
        foreach (var communityId in communityIds.Distinct())
        {
            if (await GetAsync(userId, communityId, null, cancellationToken).ConfigureAwait(false) is { } access)
            {
                result[communityId] = access;
            }
        }

        return result;
    }
}
