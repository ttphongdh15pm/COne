using COne.Application.Authorization;
using COne.Domain.Communities;
using COne.Domain.Notifications;
using COne.Domain.Users;

namespace COne.Application.Communities;

public enum MemberStatus
{
    Ok = 0,
    NotFound = 1,
    Forbidden = 2,
    Invalid = 3,
    Conflict = 4,

    /// <summary>The community would be left without an owner.</summary>
    LastOwner = 5,
}

public sealed record InviteResult(
    MemberStatus Status,
    IReadOnlyList<string> Invited,
    IReadOnlyList<string> NotFound,
    IReadOnlyList<string> AlreadyMembers,
    IReadOnlyList<string> AlreadyInvited);

/// <summary>Notification types written for the in-app bell (CT-081 shows them).</summary>
public static class MemberNotificationTypes
{
    public const string Invited = "community.invitation";
    public const string InvitationAccepted = "community.invitation.accepted";
    public const string InvitationDeclined = "community.invitation.declined";
    public const string JoinRequested = "community.join.requested";
    public const string JoinApproved = "community.join.approved";
    public const string JoinRejected = "community.join.rejected";
    public const string Removed = "community.member.removed";

    public const string CommunityTarget = "community";
    public const string InvitationTarget = "invitation";
}

/// <summary>
/// Members of a community (FR-12, CT-022). The Api filter checks the community permission first;
/// this service adds the rules that depend on the people involved (who may give which role, the last owner).
/// </summary>
public sealed class MemberService(IMemberRepository repository, TimeProvider timeProvider)
{
    public const int MaxInvitesPerRequest = 200;
    public const int MaxPageSize = 100;

    public async Task<MemberPage> ListMembersAsync(Guid communityId, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        return await repository.ListMembersAsync(
            communityId, string.IsNullOrWhiteSpace(search) ? null : search.Trim(), (page - 1) * pageSize, pageSize, timeProvider.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<IReadOnlyList<User>> SearchUsersAsync(string? search, int take, CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(search) || search.Trim().Length < 2
            ? Task.FromResult<IReadOnlyList<User>>([])
            : repository.SearchUsersAsync(search.Trim(), Math.Clamp(take, 1, 20), cancellationToken);

    /// <summary>Invite people who already have an account; they accept in the app.</summary>
    public async Task<InviteResult> InviteAsync(
        CurrentUser actor, Guid communityId, IEnumerable<string> emails, MembershipRole role, DateTimeOffset? expiresAt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(emails);
        var now = timeProvider.GetUtcNow();

        var actorRole = await ActorRoleAsync(actor, communityId, now, cancellationToken).ConfigureAwait(false);
        if (actorRole is not { } inviterRole || !PermissionMatrix.CanAssignRole(inviterRole, role))
        {
            return Rejected(MemberStatus.Forbidden);
        }

        var wanted = emails
            .SelectMany(e => (e ?? string.Empty).Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries))
            .Select(e => e.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();
        var community = await repository.FindCommunityAsync(communityId, cancellationToken).ConfigureAwait(false);
        if (wanted.Count == 0 || wanted.Count > MaxInvitesPerRequest || community is null || community.IsArchived || !ValidExpiry(role, expiresAt, now))
        {
            return Rejected(MemberStatus.Invalid);
        }

        var users = await repository.FindUsersByEmailsAsync(wanted, cancellationToken).ConfigureAwait(false);
        var pending = (await repository.ListPendingInviteeIdsAsync(communityId, cancellationToken).ConfigureAwait(false)).ToHashSet();
        List<string> invited = [], alreadyMembers = [], alreadyInvited = [];

        foreach (var user in users)
        {
            var membership = await repository.FindMembershipAsync(communityId, user.Id, cancellationToken).ConfigureAwait(false);
            if (membership is not null && membership.IsActiveAt(now))
            {
                alreadyMembers.Add(user.Email);
            }
            else if (pending.Contains(user.Id))
            {
                alreadyInvited.Add(user.Email);
            }
            else
            {
                var invitation = Invitation.Create(communityId, user.Id, actor.UserId, role, expiresAt, now);
                repository.Add(invitation);
                repository.Add(Notification.Create(
                    user.Id, MemberNotificationTypes.Invited, community.Name, MemberNotificationTypes.InvitationTarget, invitation.Id, now));
                invited.Add(user.Email);
            }
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        var found = users.Select(u => u.Email).ToHashSet();
        return new InviteResult(MemberStatus.Ok, invited, [.. wanted.Where(e => !found.Contains(e))], alreadyMembers, alreadyInvited);
    }

    public Task<IReadOnlyList<InvitationRow>> ListInvitationsAsync(Guid communityId, CancellationToken cancellationToken) =>
        repository.ListPendingInvitationsAsync(communityId, cancellationToken);

    public async Task<MemberStatus> CancelInvitationAsync(Guid communityId, Guid invitationId, CancellationToken cancellationToken)
    {
        var invitation = await repository.FindInvitationAsync(invitationId, cancellationToken).ConfigureAwait(false);
        if (invitation is null || invitation.CommunityId != communityId)
        {
            return MemberStatus.NotFound;
        }

        if (invitation.Status != InvitationStatus.Pending)
        {
            return MemberStatus.Conflict;
        }

        invitation.Cancel(timeProvider.GetUtcNow());
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return MemberStatus.Ok;
    }

    public Task<IReadOnlyList<MyInvitationRow>> ListMyInvitationsAsync(CurrentUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return repository.ListMyPendingInvitationsAsync(user.UserId, cancellationToken);
    }

    /// <summary>The invitee accepts or declines; the inviter is told either way.</summary>
    public async Task<MemberStatus> RespondToInvitationAsync(CurrentUser user, Guid invitationId, bool accept, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var now = timeProvider.GetUtcNow();
        var invitation = await repository.FindInvitationAsync(invitationId, cancellationToken).ConfigureAwait(false);
        if (invitation is null || invitation.UserId != user.UserId)
        {
            return MemberStatus.NotFound;
        }

        var community = await repository.FindCommunityAsync(invitation.CommunityId, cancellationToken).ConfigureAwait(false);
        if (community is null)
        {
            return MemberStatus.NotFound;
        }

        if (!accept)
        {
            if (invitation.Status != InvitationStatus.Pending)
            {
                return MemberStatus.Conflict;
            }

            invitation.Decline(now);
        }
        else
        {
            if (!invitation.CanBeAcceptedAt(now) || community.IsArchived)
            {
                return MemberStatus.Conflict;
            }

            var existing = await repository.FindMembershipAsync(invitation.CommunityId, user.UserId, cancellationToken).ConfigureAwait(false);
            var membership = invitation.Accept(now);
            if (existing is null || !existing.IsActiveAt(now))
            {
                if (existing is not null)
                {
                    repository.Remove(existing);
                }

                repository.Add(membership);
            }
        }

        repository.Add(Notification.Create(
            invitation.InvitedBy,
            accept ? MemberNotificationTypes.InvitationAccepted : MemberNotificationTypes.InvitationDeclined,
            community.Name,
            MemberNotificationTypes.CommunityTarget,
            community.Id,
            now));
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return MemberStatus.Ok;
    }

    /// <summary>Asking to join a private community (the filter checked RequestToJoin). Owners and moderators are told.</summary>
    public async Task<MemberStatus> RequestToJoinAsync(CurrentUser user, Guid communityId, string? message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var now = timeProvider.GetUtcNow();
        var community = await repository.FindCommunityAsync(communityId, cancellationToken).ConfigureAwait(false);
        if (community is null || community.IsArchived)
        {
            return MemberStatus.Conflict;
        }

        if (await repository.FindPendingJoinRequestAsync(communityId, user.UserId, cancellationToken).ConfigureAwait(false) is not null)
        {
            return MemberStatus.Conflict;
        }

        if (message is { Length: > JoinRequest.MaxMessageLength })
        {
            return MemberStatus.Invalid;
        }

        repository.Add(JoinRequest.Create(communityId, user.UserId, message, now));
        foreach (var managerId in await repository.ListManagerIdsAsync(communityId, now, cancellationToken).ConfigureAwait(false))
        {
            repository.Add(Notification.Create(
                managerId, MemberNotificationTypes.JoinRequested, community.Name, MemberNotificationTypes.CommunityTarget, communityId, now));
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return MemberStatus.Ok;
    }

    public Task<IReadOnlyList<JoinRequestRow>> ListJoinRequestsAsync(Guid communityId, CancellationToken cancellationToken) =>
        repository.ListPendingJoinRequestsAsync(communityId, cancellationToken);

    /// <summary>Approve or reject; the person who asked gets an in-app notification with the result.</summary>
    public async Task<MemberStatus> DecideJoinRequestAsync(
        CurrentUser actor, Guid communityId, Guid requestId, bool approve, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var now = timeProvider.GetUtcNow();
        var request = await repository.FindJoinRequestAsync(requestId, cancellationToken).ConfigureAwait(false);
        var community = await repository.FindCommunityAsync(communityId, cancellationToken).ConfigureAwait(false);
        if (request is null || community is null || request.CommunityId != communityId)
        {
            return MemberStatus.NotFound;
        }

        if (request.Status != JoinRequestStatus.Pending)
        {
            return MemberStatus.Conflict;
        }

        if (approve)
        {
            var membership = request.Approve(actor.UserId, now);
            var existing = await repository.FindMembershipAsync(communityId, request.UserId, cancellationToken).ConfigureAwait(false);
            if (existing is null || !existing.IsActiveAt(now))
            {
                if (existing is not null)
                {
                    repository.Remove(existing);
                }

                repository.Add(membership);
            }
        }
        else
        {
            request.Reject(actor.UserId, now);
        }

        repository.Add(Notification.Create(
            request.UserId,
            approve ? MemberNotificationTypes.JoinApproved : MemberNotificationTypes.JoinRejected,
            community.Name,
            MemberNotificationTypes.CommunityTarget,
            communityId,
            now));
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return MemberStatus.Ok;
    }

    /// <summary>Owners change roles (ChangeRoles); the last owner cannot step down.</summary>
    public async Task<MemberStatus> ChangeRoleAsync(
        Guid communityId, Guid userId, MembershipRole role, DateTimeOffset? expiresAt, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var membership = await repository.FindMembershipAsync(communityId, userId, cancellationToken).ConfigureAwait(false);
        if (membership is null || !membership.IsActiveAt(now))
        {
            return MemberStatus.NotFound;
        }

        if (!ValidExpiry(role, expiresAt, now))
        {
            return MemberStatus.Invalid;
        }

        if (membership.Role == MembershipRole.Owner && role != MembershipRole.Owner
            && await repository.CountActiveOwnersAsync(communityId, now, cancellationToken).ConfigureAwait(false) <= 1)
        {
            return MemberStatus.LastOwner;
        }

        membership.ChangeRole(role, expiresAt, now);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return MemberStatus.Ok;
    }

    /// <summary>Owners remove anyone, moderators remove members and guests. Leaving yourself goes through <see cref="LeaveAsync"/>.</summary>
    public async Task<MemberStatus> RemoveMemberAsync(CurrentUser actor, Guid communityId, Guid userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var now = timeProvider.GetUtcNow();
        if (userId == actor.UserId)
        {
            return MemberStatus.Invalid;
        }

        var membership = await repository.FindMembershipAsync(communityId, userId, cancellationToken).ConfigureAwait(false);
        if (membership is null || !membership.IsActiveAt(now))
        {
            return MemberStatus.NotFound;
        }

        var actorRole = await ActorRoleAsync(actor, communityId, now, cancellationToken).ConfigureAwait(false);
        if (actorRole is not { } role || !PermissionMatrix.CanRemoveMember(role, membership.Role))
        {
            return MemberStatus.Forbidden;
        }

        if (membership.Role == MembershipRole.Owner
            && await repository.CountActiveOwnersAsync(communityId, now, cancellationToken).ConfigureAwait(false) <= 1)
        {
            return MemberStatus.LastOwner;
        }

        var community = await repository.FindCommunityAsync(communityId, cancellationToken).ConfigureAwait(false);
        repository.Remove(membership);
        if (community is not null)
        {
            repository.Add(Notification.Create(
                userId, MemberNotificationTypes.Removed, community.Name, MemberNotificationTypes.CommunityTarget, communityId, now));
        }

        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return MemberStatus.Ok;
    }

    /// <summary>Anyone leaves, except the last owner (TS-6.3).</summary>
    public async Task<MemberStatus> LeaveAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var now = timeProvider.GetUtcNow();
        var membership = await repository.FindMembershipAsync(communityId, user.UserId, cancellationToken).ConfigureAwait(false);
        if (membership is null || !membership.IsActiveAt(now))
        {
            return MemberStatus.NotFound;
        }

        if (membership.Role == MembershipRole.Owner
            && await repository.CountActiveOwnersAsync(communityId, now, cancellationToken).ConfigureAwait(false) <= 1)
        {
            return MemberStatus.LastOwner;
        }

        repository.Remove(membership);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return MemberStatus.Ok;
    }

    private static InviteResult Rejected(MemberStatus status) => new(status, [], [], [], []);

    private static bool ValidExpiry(MembershipRole role, DateTimeOffset? expiresAt, DateTimeOffset now) =>
        role == MembershipRole.Guest
            ? expiresAt is { } expiry && expiry > now
            : expiresAt is null;

    // System admins act as owners in every community.
    private async Task<MembershipRole?> ActorRoleAsync(CurrentUser actor, Guid communityId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (actor.IsSystemAdmin)
        {
            return MembershipRole.Owner;
        }

        var membership = await repository.FindMembershipAsync(communityId, actor.UserId, cancellationToken).ConfigureAwait(false);
        return membership is not null && membership.IsActiveAt(now) ? membership.Role : null;
    }
}
