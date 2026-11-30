using COne.Domain.Communities;

namespace COne.Application.Authorization;

public enum AuthorizationOutcome
{
    Allowed = 0,

    /// <summary>The user can see the community but may not do this (HTTP 403).</summary>
    Forbidden = 1,

    /// <summary>The community does not exist or is hidden from the user (HTTP 404, TS-6.3).</summary>
    NotFound = 2,
}

/// <summary>The one place that answers "may this user do this in this community?" (CT-011).</summary>
public sealed class CommunityAuthorizer(ICommunityAccessReader reader, TimeProvider timeProvider)
{
    public async Task<AuthorizationOutcome> AuthorizeAsync(
        CurrentUser user, Guid communityId, CommunityPermission permission, Guid? channelId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        var access = await reader.GetAsync(user.UserId, communityId, channelId, cancellationToken).ConfigureAwait(false);
        return Decide(user, access, permission, timeProvider.GetUtcNow());
    }

    /// <summary>
    /// Several permissions in several communities with one read (CT-035, the home feed): for each community, the permissions
    /// that are <see cref="AuthorizationOutcome.Allowed"/>. Same rules as <see cref="AuthorizeAsync"/>, without a channel.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlySet<CommunityPermission>>> AllowedAsync(
        CurrentUser user, IReadOnlyCollection<Guid> communityIds, IReadOnlyCollection<CommunityPermission> permissions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(communityIds);
        ArgumentNullException.ThrowIfNull(permissions);
        var accesses = await reader.GetManyAsync(user.UserId, communityIds, cancellationToken).ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();
        return communityIds.Distinct().ToDictionary(
            id => id,
            id => (IReadOnlySet<CommunityPermission>)permissions
                .Where(p => Decide(user, accesses.GetValueOrDefault(id), p, now) == AuthorizationOutcome.Allowed)
                .ToHashSet());
    }

    private static AuthorizationOutcome Decide(CurrentUser user, CommunityAccess? access, CommunityPermission permission, DateTimeOffset now)
    {
        if (access is null)
        {
            return AuthorizationOutcome.NotFound;
        }

        if (user.IsSystemAdmin)
        {
            return AuthorizationOutcome.Allowed;
        }

        var role = ActiveRole(access, now);
        if (!PermissionMatrix.Allows(role, CommunityPermission.SeeInDirectory, access.Visibility))
        {
            return AuthorizationOutcome.NotFound;
        }

        return PermissionMatrix.Allows(role, permission, access.Visibility, access.ChannelAllowsMembersToPost)
            ? AuthorizationOutcome.Allowed
            : AuthorizationOutcome.Forbidden;
    }

    /// <summary>An expired guest counts as a non-member.</summary>
    private static MembershipRole? ActiveRole(CommunityAccess access, DateTimeOffset now) =>
        access.Role is { } role && (access.MembershipExpiresAt is null || access.MembershipExpiresAt > now) ? role : null;
}
