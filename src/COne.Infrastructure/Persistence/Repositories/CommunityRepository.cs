using COne.Application.Communities;
using COne.Domain.Communities;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class CommunityRepository(AppDbContext context) : ICommunityRepository
{
    public Task<Community?> FindAsync(Guid communityId, CancellationToken cancellationToken) =>
        context.Communities.FirstOrDefaultAsync(c => c.Id == communityId, cancellationToken);

    public async Task<MembershipRole?> FindActiveRoleAsync(Guid communityId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var membership = await context.Memberships.AsNoTracking()
            .Where(m => m.CommunityId == communityId && m.UserId == userId && (m.ExpiresAt == null || m.ExpiresAt > now))
            .Select(m => new { m.Role })
            .FirstOrDefaultAsync(cancellationToken);
        return membership?.Role;
    }

    public Task<int> CountActiveCreatedByAsync(Guid userId, CancellationToken cancellationToken) =>
        context.Communities.CountAsync(c => c.CreatedBy == userId && !c.IsArchived, cancellationToken);

    public Task<bool> SlugExistsAsync(string slug, CancellationToken cancellationToken) =>
        context.Communities.AnyAsync(c => c.Slug == slug, cancellationToken);

    public async Task<IReadOnlyList<DirectoryEntry>> ListDirectoryAsync(
        Guid userId, bool isSystemAdmin, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rows = await (
                from community in context.Communities.AsNoTracking()
                join membership in context.Memberships.Where(m => m.UserId == userId && (m.ExpiresAt == null || m.ExpiresAt > now))
                    on community.Id equals membership.CommunityId into memberships
                from membership in memberships.DefaultIfEmpty()
                where isSystemAdmin
                      || membership != null
                      || (community.Visibility != CommunityVisibility.InviteOnly && !community.IsArchived)
                orderby membership == null, community.Name
                select new
                {
                    community,
                    Role = membership == null ? (MembershipRole?)null : membership.Role,
                    Pending = context.JoinRequests.Any(r =>
                        r.CommunityId == community.Id && r.UserId == userId && r.Status == JoinRequestStatus.Pending),
                })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new DirectoryEntry(r.community, r.Role, r.Pending)).ToList();
    }

    public void Add(Community community, Channel defaultChannel, Membership ownerMembership)
    {
        context.Communities.Add(community);
        context.Channels.Add(defaultChannel);
        context.Memberships.Add(ownerMembership);
    }

    public Task<Membership?> FindMembershipAsync(Guid communityId, Guid userId, CancellationToken cancellationToken) =>
        context.Memberships.FirstOrDefaultAsync(m => m.CommunityId == communityId && m.UserId == userId, cancellationToken);

    public void AddMembership(Membership membership) => context.Memberships.Add(membership);

    public void RemoveMembership(Membership membership) => context.Memberships.Remove(membership);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
