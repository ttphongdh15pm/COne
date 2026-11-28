using COne.Domain.Communities;

namespace COne.Application.Communities;

/// <summary>A community as seen by one user: their active role, or null when not a member.</summary>
public sealed record DirectoryEntry(Community Community, MembershipRole? MyRole);

/// <summary>Port implemented in Infrastructure.</summary>
public interface ICommunityRepository
{
    Task<Community?> FindAsync(Guid communityId, CancellationToken cancellationToken);

    Task<MembershipRole?> FindActiveRoleAsync(Guid communityId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Communities the user created that are not archived (the per-user limit, CT-020).</summary>
    Task<int> CountActiveCreatedByAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> SlugExistsAsync(string slug, CancellationToken cancellationToken);

    /// <summary>
    /// What the user may see in the directory: public and private communities that are not archived,
    /// plus every community the user is an active member of. Admins see everything.
    /// </summary>
    Task<IReadOnlyList<DirectoryEntry>> ListDirectoryAsync(Guid userId, bool isSystemAdmin, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Community community, Channel defaultChannel, Membership ownerMembership);

    Task<Membership?> FindMembershipAsync(Guid communityId, Guid userId, CancellationToken cancellationToken);

    void AddMembership(Membership membership);

    void RemoveMembership(Membership membership);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
