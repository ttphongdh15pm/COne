using COne.Application.Authorization;
using COne.Application.Communities;
using COne.Domain.Communities;

namespace COne.Application.Tests.Communities;

public sealed class CommunityServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);

    private readonly InMemoryCommunityRepository _repository = new();
    private readonly CurrentUser _user = new(Guid.CreateVersion7(), IsSystemAdmin: false);
    private readonly CurrentUser _admin = new(Guid.CreateVersion7(), IsSystemAdmin: true);

    private CommunityService Service(int maxPerUser = 5) =>
        new(_repository, new CommunityLimits(maxPerUser), new FixedTime(Now));

    [Fact]
    public async Task CreateAsync_makes_the_creator_owner_with_a_default_channel()
    {
        var result = await Service().CreateAsync(_user, "Platform Team", "About", CommunityVisibility.Public, CancellationToken.None);

        result.Status.ShouldBe(CreateCommunityStatus.Created);
        result.Community.ShouldNotBeNull();
        result.Community.Slug.ShouldBe("platform-team");
        result.Community.CreatedBy.ShouldBe(_user.UserId);
        result.DefaultChannel.ShouldNotBeNull();
        result.DefaultChannel.IsDefault.ShouldBeTrue();
        result.DefaultChannel.Name.ShouldBe(Channel.DefaultName);
        var owner = _repository.Memberships.ShouldHaveSingleItem();
        owner.UserId.ShouldBe(_user.UserId);
        owner.Role.ShouldBe(MembershipRole.Owner);
    }

    [Fact]
    public async Task CreateAsync_numbers_duplicate_slugs()
    {
        var service = Service();
        await service.CreateAsync(_user, "Team", null, CommunityVisibility.Private, CancellationToken.None);
        var second = await service.CreateAsync(_user, "Team", null, CommunityVisibility.Private, CancellationToken.None);

        second.Community.ShouldNotBeNull();
        second.Community.Slug.ShouldBe("team-2");
    }

    [Fact]
    public async Task CreateAsync_stops_regular_users_at_the_limit()
    {
        var service = Service(maxPerUser: 2);
        await service.CreateAsync(_user, "One", null, CommunityVisibility.Private, CancellationToken.None);
        await service.CreateAsync(_user, "Two", null, CommunityVisibility.Private, CancellationToken.None);

        var third = await service.CreateAsync(_user, "Three", null, CommunityVisibility.Private, CancellationToken.None);

        third.Status.ShouldBe(CreateCommunityStatus.LimitReached);
        _repository.Communities.Count.ShouldBe(2);
    }

    [Fact]
    public async Task CreateAsync_does_not_count_archived_communities()
    {
        var service = Service(maxPerUser: 1);
        var first = await service.CreateAsync(_user, "One", null, CommunityVisibility.Private, CancellationToken.None);
        first.Community.ShouldNotBeNull();
        await service.SetArchivedAsync(first.Community.Id, archived: true, CancellationToken.None);

        var second = await service.CreateAsync(_user, "Two", null, CommunityVisibility.Private, CancellationToken.None);

        second.Status.ShouldBe(CreateCommunityStatus.Created);
    }

    [Fact]
    public async Task CreateAsync_has_no_limit_for_admins()
    {
        var service = Service(maxPerUser: 1);

        for (var i = 0; i < 3; i++)
        {
            (await service.CreateAsync(_admin, $"Admin {i}", null, CommunityVisibility.Private, CancellationToken.None))
                .Status.ShouldBe(CreateCommunityStatus.Created);
        }
    }

    [Fact]
    public async Task JoinAsync_adds_a_member_but_not_to_archived_communities()
    {
        var service = Service();
        var open = (await service.CreateAsync(_admin, "Open", null, CommunityVisibility.Public, CancellationToken.None)).Community;
        var archived = (await service.CreateAsync(_admin, "Old", null, CommunityVisibility.Public, CancellationToken.None)).Community;
        open.ShouldNotBeNull();
        archived.ShouldNotBeNull();
        await service.SetArchivedAsync(archived.Id, archived: true, CancellationToken.None);

        (await service.JoinAsync(_user, open.Id, CancellationToken.None)).ShouldBeTrue();
        (await service.JoinAsync(_user, archived.Id, CancellationToken.None)).ShouldBeFalse();

        _repository.Memberships.ShouldContain(m => m.CommunityId == open.Id && m.UserId == _user.UserId && m.Role == MembershipRole.Member);
        _repository.Memberships.ShouldNotContain(m => m.CommunityId == archived.Id && m.UserId == _user.UserId);
    }

    [Fact]
    public async Task UpdateAsync_returns_null_for_unknown_communities()
    {
        (await Service().UpdateAsync(Guid.CreateVersion7(), "X", null, CommunityVisibility.Public, CancellationToken.None)).ShouldBeNull();
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class InMemoryCommunityRepository : ICommunityRepository
    {
        public List<Community> Communities { get; } = [];

        public List<Channel> Channels { get; } = [];

        public List<Membership> Memberships { get; } = [];

        public Task<Community?> FindAsync(Guid communityId, CancellationToken cancellationToken) =>
            Task.FromResult(Communities.FirstOrDefault(c => c.Id == communityId));

        public Task<MembershipRole?> FindActiveRoleAsync(Guid communityId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult(Memberships.FirstOrDefault(m => m.CommunityId == communityId && m.UserId == userId && m.IsActiveAt(now))?.Role);

        public Task<int> CountActiveCreatedByAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Communities.Count(c => c.CreatedBy == userId && !c.IsArchived));

        public Task<bool> SlugExistsAsync(string slug, CancellationToken cancellationToken) =>
            Task.FromResult(Communities.Any(c => c.Slug == slug));

        public Task<IReadOnlyList<DirectoryEntry>> ListDirectoryAsync(
            Guid userId, bool isSystemAdmin, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DirectoryEntry>>(Communities.Select(c => new DirectoryEntry(c, null)).ToList());

        public void Add(Community community, Channel defaultChannel, Membership ownerMembership)
        {
            Communities.Add(community);
            Channels.Add(defaultChannel);
            Memberships.Add(ownerMembership);
        }

        public Task<Membership?> FindMembershipAsync(Guid communityId, Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Memberships.FirstOrDefault(m => m.CommunityId == communityId && m.UserId == userId));

        public void AddMembership(Membership membership) => Memberships.Add(membership);

        public void RemoveMembership(Membership membership) => Memberships.Remove(membership);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
