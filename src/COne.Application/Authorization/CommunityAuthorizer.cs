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
        if (access is null)
        {
            return AuthorizationOutcome.NotFound;
        }

        if (user.IsSystemAdmin)
        {
            return AuthorizationOutcome.Allowed;
        }

        var role = ActiveRole(access, timeProvider.GetUtcNow());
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
