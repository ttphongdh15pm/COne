using COne.Domain.Communities;
using COne.Domain.Notifications;
using COne.Domain.Users;

namespace COne.Application.Communities;

public sealed record MemberRow(User User, Membership Membership);

public sealed record MemberPage(IReadOnlyList<MemberRow> Items, int Total);

public sealed record InvitationRow(Invitation Invitation, User User);

public sealed record MyInvitationRow(Invitation Invitation, Community Community, User InvitedBy);

public sealed record JoinRequestRow(JoinRequest Request, User User);

/// <summary>Port for memberships, invitations and join requests (CT-022); implemented in Infrastructure.</summary>
public interface IMemberRepository
{
    Task<Community?> FindCommunityAsync(Guid communityId, CancellationToken cancellationToken);

    Task<Membership?> FindMembershipAsync(Guid communityId, Guid userId, CancellationToken cancellationToken);

    Task<int> CountActiveOwnersAsync(Guid communityId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Active members whose name or email contains the search text, ordered by name.</summary>
    Task<MemberPage> ListMembersAsync(
        Guid communityId, string? search, int skip, int take, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Active owners and moderators, who hear about new join requests.</summary>
    Task<IReadOnlyList<Guid>> ListManagerIdsAsync(Guid communityId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Active accounts with these (lower case) emails.</summary>
    Task<IReadOnlyList<User>> FindUsersByEmailsAsync(IReadOnlyCollection<string> emails, CancellationToken cancellationToken);

    Task<IReadOnlyList<User>> SearchUsersAsync(string search, int take, CancellationToken cancellationToken);

    Task<Invitation?> FindInvitationAsync(Guid invitationId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListPendingInviteeIdsAsync(Guid communityId, CancellationToken cancellationToken);

    Task<IReadOnlyList<InvitationRow>> ListPendingInvitationsAsync(Guid communityId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MyInvitationRow>> ListMyPendingInvitationsAsync(Guid userId, CancellationToken cancellationToken);

    Task<JoinRequest?> FindJoinRequestAsync(Guid requestId, CancellationToken cancellationToken);

    Task<JoinRequest?> FindPendingJoinRequestAsync(Guid communityId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<JoinRequestRow>> ListPendingJoinRequestsAsync(Guid communityId, CancellationToken cancellationToken);

    void Add(Membership membership);

    void Remove(Membership membership);

    void Add(Invitation invitation);

    void Add(JoinRequest request);

    void Add(Notification notification);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
