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

    private sealed class FixedAccessReader(CommunityAccess? access) : ICommunityAccessReader
    {
        public Task<CommunityAccess?> GetAsync(Guid userId, Guid communityId, Guid? channelId, CancellationToken cancellationToken) =>
            Task.FromResult(access);
    }
}
