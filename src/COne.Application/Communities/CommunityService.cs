using COne.Application.Authorization;
using COne.Domain.Communities;

namespace COne.Application.Communities;

public enum CreateCommunityStatus
{
    Created = 0,
    LimitReached = 1,
}

public sealed record CreateCommunityResult(CreateCommunityStatus Status, Community? Community, Channel? DefaultChannel);

/// <summary>Use cases for communities (FR-10, CT-020). Permission checks happen in the Api filter (TS-6.3).</summary>
public sealed class CommunityService(ICommunityRepository communities, CommunityLimits limits, TimeProvider timeProvider)
{
    /// <summary>Anyone signed in may create a community; regular users up to the limit, admins without one.</summary>
    public async Task<CreateCommunityResult> CreateAsync(
        CurrentUser user, string name, string? description, CommunityVisibility visibility, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (!user.IsSystemAdmin
            && await communities.CountActiveCreatedByAsync(user.UserId, cancellationToken).ConfigureAwait(false) >= limits.MaxPerUser)
        {
            return new CreateCommunityResult(CreateCommunityStatus.LimitReached, null, null);
        }

        var now = timeProvider.GetUtcNow();
        var slug = await UniqueSlugAsync(Slug.From(name), cancellationToken).ConfigureAwait(false);
        var community = Community.Create(name, slug, description, visibility, user.UserId, now);
        var channel = Channel.Create(community.Id, Channel.DefaultName, isDefault: true, membersCanPost: false, sortOrder: 0, now);

        // The creator becomes the owner.
        var owner = Membership.Create(community.Id, user.UserId, MembershipRole.Owner, expiresAt: null, now);

        communities.Add(community, channel, owner);
        await communities.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new CreateCommunityResult(CreateCommunityStatus.Created, community, channel);
    }

    public async Task<Community?> UpdateAsync(
        Guid communityId, string name, string? description, CommunityVisibility visibility, CancellationToken cancellationToken)
    {
        var community = await communities.FindAsync(communityId, cancellationToken).ConfigureAwait(false);
        if (community is null)
        {
            return null;
        }

        community.Update(name, description, visibility, timeProvider.GetUtcNow());
        await communities.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return community;
    }

    /// <summary>Sets (or clears, with null) the cover image. Returns the community and the key of the image it replaced.</summary>
    public async Task<(Community? Community, string? PreviousKey)> SetCoverImageAsync(Guid communityId, string? key, CancellationToken cancellationToken)
    {
        var community = await communities.FindAsync(communityId, cancellationToken).ConfigureAwait(false);
        if (community is null)
        {
            return (null, null);
        }

        var previous = community.SetCoverImage(key, timeProvider.GetUtcNow());
        await communities.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (community, previous);
    }

    public async Task<Community?> SetArchivedAsync(Guid communityId, bool archived, CancellationToken cancellationToken)
    {
        var community = await communities.FindAsync(communityId, cancellationToken).ConfigureAwait(false);
        if (community is null)
        {
            return null;
        }

        if (archived)
        {
            community.Archive(timeProvider.GetUtcNow());
        }
        else
        {
            community.Restore(timeProvider.GetUtcNow());
        }

        await communities.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return community;
    }

    /// <summary>
    /// Joining a public community directly (the filter already checked JoinDirectly). Archived communities
    /// cannot be joined. An expired guest membership is replaced by a member one.
    /// </summary>
    public async Task<bool> JoinAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var community = await communities.FindAsync(communityId, cancellationToken).ConfigureAwait(false);
        if (community is null || community.IsArchived)
        {
            return false;
        }

        if (await communities.FindMembershipAsync(communityId, user.UserId, cancellationToken).ConfigureAwait(false) is { } expired)
        {
            communities.RemoveMembership(expired);
        }

        communities.AddMembership(Membership.Create(communityId, user.UserId, MembershipRole.Member, expiresAt: null, timeProvider.GetUtcNow()));
        await communities.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public Task<IReadOnlyList<DirectoryEntry>> ListDirectoryAsync(CurrentUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return communities.ListDirectoryAsync(user.UserId, user.IsSystemAdmin, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<MembershipRole?> FindActiveRoleAsync(CurrentUser user, Guid communityId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return communities.FindActiveRoleAsync(communityId, user.UserId, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task<Community?> FindAsync(Guid communityId, CancellationToken cancellationToken) =>
        communities.FindAsync(communityId, cancellationToken);

    private async Task<string> UniqueSlugAsync(string baseSlug, CancellationToken cancellationToken)
    {
        for (var number = 1; number < 1000; number++)
        {
            var candidate = Slug.WithSuffix(baseSlug, number);
            if (!await communities.SlugExistsAsync(candidate, cancellationToken).ConfigureAwait(false))
            {
                return candidate;
            }
        }

        // Practically unreachable; a random tail keeps the slug unique.
        return Slug.WithSuffix(baseSlug, Random.Shared.Next(1000, int.MaxValue));
    }
}
