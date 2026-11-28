using COne.Application.Communities;
using COne.Domain.Communities;
using COne.Domain.Notifications;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class MemberRepository(AppDbContext context) : IMemberRepository
{
    public Task<Community?> FindCommunityAsync(Guid communityId, CancellationToken cancellationToken) =>
        context.Communities.FirstOrDefaultAsync(c => c.Id == communityId, cancellationToken);

    public Task<Membership?> FindMembershipAsync(Guid communityId, Guid userId, CancellationToken cancellationToken) =>
        context.Memberships.FirstOrDefaultAsync(m => m.CommunityId == communityId && m.UserId == userId, cancellationToken);

    public Task<int> CountActiveOwnersAsync(Guid communityId, DateTimeOffset now, CancellationToken cancellationToken) =>
        context.Memberships.CountAsync(
            m => m.CommunityId == communityId && m.Role == MembershipRole.Owner && (m.ExpiresAt == null || m.ExpiresAt > now),
            cancellationToken);

    public async Task<MemberPage> ListMembersAsync(
        Guid communityId, string? search, int skip, int take, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var query =
            from membership in context.Memberships.AsNoTracking()
            join user in context.Users.AsNoTracking() on membership.UserId equals user.Id
            where membership.CommunityId == communityId && (membership.ExpiresAt == null || membership.ExpiresAt > now)
            select new { user, membership };

        if (search is not null)
        {
            var pattern = "%" + EscapeLike(search) + "%";
            query = query.Where(r => EF.Functions.ILike(r.user.DisplayName, pattern, "\\") || EF.Functions.ILike(r.user.Email, pattern, "\\"));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(r => r.user.DisplayName).ThenBy(r => r.user.Email)
            .Skip(skip).Take(take)
            .ToListAsync(cancellationToken);
        return new MemberPage([.. rows.Select(r => new MemberRow(r.user, r.membership))], total);
    }

    public async Task<IReadOnlyList<Guid>> ListManagerIdsAsync(Guid communityId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await context.Memberships.AsNoTracking()
            .Where(m => m.CommunityId == communityId
                        && (m.Role == MembershipRole.Owner || m.Role == MembershipRole.Moderator)
                        && (m.ExpiresAt == null || m.ExpiresAt > now))
            .Select(m => m.UserId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<User>> FindUsersByEmailsAsync(IReadOnlyCollection<string> emails, CancellationToken cancellationToken) =>
        await context.Users.AsNoTracking().Where(u => u.IsActive && emails.Contains(u.Email)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<User>> SearchUsersAsync(string search, int take, CancellationToken cancellationToken)
    {
        var pattern = "%" + EscapeLike(search) + "%";
        return await context.Users.AsNoTracking()
            .Where(u => u.IsActive && (EF.Functions.ILike(u.DisplayName, pattern, "\\") || EF.Functions.ILike(u.Email, pattern, "\\")))
            .OrderBy(u => u.DisplayName)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public Task<Invitation?> FindInvitationAsync(Guid invitationId, CancellationToken cancellationToken) =>
        context.Invitations.FirstOrDefaultAsync(i => i.Id == invitationId, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListPendingInviteeIdsAsync(Guid communityId, CancellationToken cancellationToken) =>
        await context.Invitations.AsNoTracking()
            .Where(i => i.CommunityId == communityId && i.Status == InvitationStatus.Pending)
            .Select(i => i.UserId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<InvitationRow>> ListPendingInvitationsAsync(Guid communityId, CancellationToken cancellationToken)
    {
        var rows = await (
                from invitation in context.Invitations.AsNoTracking()
                join user in context.Users.AsNoTracking() on invitation.UserId equals user.Id
                where invitation.CommunityId == communityId && invitation.Status == InvitationStatus.Pending
                orderby invitation.CreatedAt descending
                select new { invitation, user })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new InvitationRow(r.invitation, r.user))];
    }

    public async Task<IReadOnlyList<MyInvitationRow>> ListMyPendingInvitationsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var rows = await (
                from invitation in context.Invitations.AsNoTracking()
                join community in context.Communities.AsNoTracking() on invitation.CommunityId equals community.Id
                join inviter in context.Users.AsNoTracking() on invitation.InvitedBy equals inviter.Id
                where invitation.UserId == userId && invitation.Status == InvitationStatus.Pending && !community.IsArchived
                orderby invitation.CreatedAt descending
                select new { invitation, community, inviter })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new MyInvitationRow(r.invitation, r.community, r.inviter))];
    }

    public Task<JoinRequest?> FindJoinRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        context.JoinRequests.FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);

    public Task<JoinRequest?> FindPendingJoinRequestAsync(Guid communityId, Guid userId, CancellationToken cancellationToken) =>
        context.JoinRequests.FirstOrDefaultAsync(
            r => r.CommunityId == communityId && r.UserId == userId && r.Status == JoinRequestStatus.Pending, cancellationToken);

    public async Task<IReadOnlyList<JoinRequestRow>> ListPendingJoinRequestsAsync(Guid communityId, CancellationToken cancellationToken)
    {
        var rows = await (
                from request in context.JoinRequests.AsNoTracking()
                join user in context.Users.AsNoTracking() on request.UserId equals user.Id
                where request.CommunityId == communityId && request.Status == JoinRequestStatus.Pending
                orderby request.CreatedAt
                select new { request, user })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new JoinRequestRow(r.request, r.user))];
    }

    public void Add(Membership membership) => context.Memberships.Add(membership);

    public void Remove(Membership membership) => context.Memberships.Remove(membership);

    public void Add(Invitation invitation) => context.Invitations.Add(invitation);

    public void Add(JoinRequest request) => context.JoinRequests.Add(request);

    public void Add(Notification notification) => context.Notifications.Add(notification);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
