using COne.Application.Authorization;
using COne.Domain.Communities;

namespace COne.Application.Tests.Authorization;

public sealed class CommunityAuthorizerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 6, 0, 0, TimeSpan.Zero);
    private static readonly CurrentUser User = new(Guid.CreateVersion7(), IsSystemAdmin: false);
    private static readonly CurrentUser Admin = new(Guid.CreateVersion7(), IsSystemAdmin: true);

    private static Task<AuthorizationOutcome> Authorize(
        CommunityAccess? access, CommunityPermission permission, CurrentUser? user = null) =>
        new CommunityAuthorizer(new FixedAccessReader(access), new FixedTimeProvider(Now))
            .AuthorizeAsync(user ?? User, Guid.CreateVersion7(), permission, channelId: null, CancellationToken.None);

    private static CommunityAccess Access(CommunityVisibility visibility, MembershipRole? role, DateTimeOffset? expiresAt = null, bool membersCanPost = false) =>
        new(visibility, role, expiresAt, membersCanPost);

    [Fact]
    public async Task Missing_community_is_not_found_even_for_admins()
    {
        (await Authorize(null, CommunityPermission.ViewCommunity, Admin)).ShouldBe(AuthorizationOutcome.NotFound);
    }

    [Theory]
    [InlineData(CommunityVisibility.InviteOnly)]
    [InlineData(CommunityVisibility.Private)]
    public async Task Hidden_community_looks_missing_to_non_members(CommunityVisibility visibility)
    {
        var expected = visibility == CommunityVisibility.InviteOnly ? AuthorizationOutcome.NotFound : AuthorizationOutcome.Forbidden;

        (await Authorize(Access(visibility, null), CommunityPermission.ReadPosts)).ShouldBe(expected);
    }

    [Fact]
    public async Task Non_member_reads_a_public_community_but_cannot_comment()
    {
        var access = Access(CommunityVisibility.Public, null);

        (await Authorize(access, CommunityPermission.ViewCommunity)).ShouldBe(AuthorizationOutcome.Allowed);
        (await Authorize(access, CommunityPermission.Comment)).ShouldBe(AuthorizationOutcome.Forbidden);
    }

    [Fact]
    public async Task Member_without_permission_is_forbidden()
    {
        (await Authorize(Access(CommunityVisibility.Private, MembershipRole.Member), CommunityPermission.ManageEvents))
            .ShouldBe(AuthorizationOutcome.Forbidden);
    }

    [Fact]
    public async Task Expired_guest_is_treated_as_a_non_member()
    {
        var active = Access(CommunityVisibility.InviteOnly, MembershipRole.Guest, Now.AddDays(1));
        var expired = Access(CommunityVisibility.InviteOnly, MembershipRole.Guest, Now.AddSeconds(-1));

        (await Authorize(active, CommunityPermission.ReadPosts)).ShouldBe(AuthorizationOutcome.Allowed);
        (await Authorize(expired, CommunityPermission.ReadPosts)).ShouldBe(AuthorizationOutcome.NotFound);
    }

    [Fact]
    public async Task Channel_flag_decides_whether_members_post()
    {
        (await Authorize(Access(CommunityVisibility.Private, MembershipRole.Member, membersCanPost: false), CommunityPermission.CreatePost))
            .ShouldBe(AuthorizationOutcome.Forbidden);
        (await Authorize(Access(CommunityVisibility.Private, MembershipRole.Member, membersCanPost: true), CommunityPermission.CreatePost))
            .ShouldBe(AuthorizationOutcome.Allowed);
    }

    [Fact]
    public async Task System_admin_may_do_everything_in_any_existing_community()
    {
        (await Authorize(Access(CommunityVisibility.InviteOnly, null), CommunityPermission.EditCommunity, Admin))
            .ShouldBe(AuthorizationOutcome.Allowed);
    }

    [Fact]
    public async Task AllowedAsync_answers_several_permissions_per_community_like_AuthorizeAsync()
    {
        var moderated = Guid.CreateVersion7();
        var member = Guid.CreateVersion7();
        var expiredGuest = Guid.CreateVersion7();
        var missing = Guid.CreateVersion7();
        var reader = new MapAccessReader(new Dictionary<Guid, CommunityAccess>
        {
            [moderated] = Access(CommunityVisibility.Public, MembershipRole.Moderator),
            [member] = Access(CommunityVisibility.Private, MembershipRole.Member),
            [expiredGuest] = Access(CommunityVisibility.Public, MembershipRole.Guest, Now.AddDays(-1)),
        });
        var authorizer = new CommunityAuthorizer(reader, new FixedTimeProvider(Now));
        CommunityPermission[] asked = [CommunityPermission.EditAnyPost, CommunityPermission.HandleReports, CommunityPermission.React];

        var allowed = await authorizer.AllowedAsync(User, [moderated, member, expiredGuest, missing], asked, CancellationToken.None);

        allowed[moderated].ShouldBe(asked, ignoreOrder: true);
        allowed[member].ShouldBe([CommunityPermission.React]);
        allowed[expiredGuest].ShouldBeEmpty();
        allowed[missing].ShouldBeEmpty();
        reader.Calls.ShouldBe(1);
        foreach (var id in new[] { moderated, member, expiredGuest, missing })
        {
            foreach (var permission in asked)
            {
                var single = await authorizer.AuthorizeAsync(User, id, permission, null, CancellationToken.None);
                allowed[id].Contains(permission).ShouldBe(single == AuthorizationOutcome.Allowed);
            }
        }

        (await authorizer.AllowedAsync(Admin, [member, missing], asked, CancellationToken.None))[member].ShouldBe(asked, ignoreOrder: true);
    }

    private sealed class MapAccessReader(IReadOnlyDictionary<Guid, CommunityAccess> accesses) : ICommunityAccessReader
    {
        public int Calls { get; private set; }

        public Task<CommunityAccess?> GetAsync(Guid userId, Guid communityId, Guid? channelId, CancellationToken cancellationToken) =>
            Task.FromResult(accesses.GetValueOrDefault(communityId));

        public Task<IReadOnlyDictionary<Guid, CommunityAccess>> GetManyAsync(
            Guid userId, IReadOnlyCollection<Guid> communityIds, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyDictionary<Guid, CommunityAccess>>(
                communityIds.Where(accesses.ContainsKey).ToDictionary(id => id, id => accesses[id]));
        }
    }

    private sealed class FixedAccessReader(CommunityAccess? access) : ICommunityAccessReader
    {
        public Task<CommunityAccess?> GetAsync(Guid userId, Guid communityId, Guid? channelId, CancellationToken cancellationToken) =>
            Task.FromResult(access);
    }
}
