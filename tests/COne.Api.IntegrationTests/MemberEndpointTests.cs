using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Users;

namespace COne.Api.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class MemberEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private sealed record Person(HttpClient Client, string Email, Guid Id) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }

    /// <summary>A signed-in user whose account exists (provisioned through /api/me).</summary>
    private async Task<Person> NewPersonAsync(params string[] roles)
    {
        var subject = $"sub-{Guid.NewGuid():N}";
        var email = $"{subject}@tma.com.vn";
        var client = factory.CreateClientFor(subject, email, "Person " + subject[^6..], roles);
        var me = (await client.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull();
        return new Person(client, email, me.Id);
    }

    private static async Task<CommunityResponse> CreateCommunityAsync(Person owner, string visibility)
    {
        using var response = await owner.Client.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Members", null, visibility));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
    }

    private static async Task<InviteMembersResponse> InviteAsync(Person inviter, Guid communityId, string role, params string[] emails)
    {
        using var response = await inviter.Client.PostAsJsonAsync(
            Url($"/api/communities/{communityId}/invitations"), new InviteMembersRequest(emails, role, null));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<InviteMembersResponse>()).ShouldNotBeNull();
    }

    private static async Task AcceptAllAsync(Person person)
    {
        var invitations = (await person.Client.GetFromJsonAsync<List<MyInvitationResponse>>(Url("/api/me/invitations"))).ShouldNotBeNull();
        foreach (var invitation in invitations)
        {
            (await person.Client.PostAsync(Url($"/api/me/invitations/{invitation.Id}/accept"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }
    }

    private static async Task<PagedResponse<MemberResponse>> MembersAsync(Person viewer, Guid communityId, string query = "") =>
        (await viewer.Client.GetFromJsonAsync<PagedResponse<MemberResponse>>(Url($"/api/communities/{communityId}/members{query}"))).ShouldNotBeNull();

    [Fact]
    public async Task Invited_people_accept_in_the_app_with_the_chosen_role()
    {
        using var owner = await NewPersonAsync();
        using var invitee = await NewPersonAsync();
        var community = await CreateCommunityAsync(owner, CommunityVisibilities.InviteOnly);

        var result = await InviteAsync(owner, community.Id, MembershipRoles.Moderator, $"{invitee.Email}\nnobody-{Guid.NewGuid():N}@tma.com.vn");

        result.Invited.ShouldBe([invitee.Email]);
        result.NotFound.ShouldHaveSingleItem();
        var mine = (await invitee.Client.GetFromJsonAsync<List<MyInvitationResponse>>(Url("/api/me/invitations"))).ShouldNotBeNull();
        var invitation = mine.ShouldHaveSingleItem();
        invitation.CommunityName.ShouldBe("Members");
        invitation.Role.ShouldBe(MembershipRoles.Moderator);

        await AcceptAllAsync(invitee);

        var fetched = (await invitee.Client.GetFromJsonAsync<CommunityResponse>(Url($"/api/communities/{community.Id}"))).ShouldNotBeNull();
        fetched.MyRole.ShouldBe(MembershipRoles.Moderator);
        (await InviteAsync(owner, community.Id, MembershipRoles.Member, invitee.Email)).AlreadyMembers.ShouldBe([invitee.Email]);
    }

    [Fact]
    public async Task Declined_invitation_does_not_add_the_member_and_cannot_be_reused()
    {
        using var owner = await NewPersonAsync();
        using var invitee = await NewPersonAsync();
        var community = await CreateCommunityAsync(owner, CommunityVisibilities.Private);
        await InviteAsync(owner, community.Id, MembershipRoles.Member, invitee.Email);
        var invitation = (await invitee.Client.GetFromJsonAsync<List<MyInvitationResponse>>(Url("/api/me/invitations"))).ShouldNotBeNull().Single();

        (await invitee.Client.PostAsync(Url($"/api/me/invitations/{invitation.Id}/decline"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await invitee.Client.PostAsync(Url($"/api/me/invitations/{invitation.Id}/accept"), null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await MembersAsync(owner, community.Id)).Total.ShouldBe(1);
    }

    [Fact]
    public async Task Moderators_invite_members_but_not_moderators()
    {
        using var owner = await NewPersonAsync();
        using var moderator = await NewPersonAsync();
        using var other = await NewPersonAsync();
        var community = await CreateCommunityAsync(owner, CommunityVisibilities.Private);
        await InviteAsync(owner, community.Id, MembershipRoles.Moderator, moderator.Email);
        await AcceptAllAsync(moderator);

        using var asModerator = await moderator.Client.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/invitations"), new InviteMembersRequest([other.Email], MembershipRoles.Moderator, null));
        asModerator.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await InviteAsync(moderator, community.Id, MembershipRoles.Member, other.Email)).Invited.ShouldBe([other.Email]);
    }

    [Fact]
    public async Task Someone_elses_invitation_cannot_be_accepted()
    {
        using var owner = await NewPersonAsync();
        using var invitee = await NewPersonAsync();
        using var stranger = await NewPersonAsync();
        var community = await CreateCommunityAsync(owner, CommunityVisibilities.Private);
        await InviteAsync(owner, community.Id, MembershipRoles.Member, invitee.Email);
        var invitation = (await invitee.Client.GetFromJsonAsync<List<MyInvitationResponse>>(Url("/api/me/invitations"))).ShouldNotBeNull().Single();

        using var response = await stranger.Client.PostAsync(Url($"/api/me/invitations/{invitation.Id}/accept"), null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Join_requests_are_approved_or_rejected_and_the_requester_is_notified()
    {
        using var owner = await NewPersonAsync();
        using var approved = await NewPersonAsync();
        using var rejected = await NewPersonAsync();
        var community = await CreateCommunityAsync(owner, CommunityVisibilities.Private);
        var requestsUrl = Url($"/api/communities/{community.Id}/join-requests");

        (await approved.Client.PostAsJsonAsync(requestsUrl, new CreateJoinRequestRequest("Hi"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await approved.Client.PostAsJsonAsync(requestsUrl, new CreateJoinRequestRequest(null))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await rejected.Client.PostAsJsonAsync(requestsUrl, new CreateJoinRequestRequest(null))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var directory = (await approved.Client.GetFromJsonAsync<List<CommunityResponse>>(Url("/api/communities"))).ShouldNotBeNull();
        directory.Single(c => c.Id == community.Id).JoinRequestPending.ShouldBeTrue();

        var pending = (await owner.Client.GetFromJsonAsync<List<JoinRequestResponse>>(requestsUrl)).ShouldNotBeNull();
        pending.Count.ShouldBe(2);
        pending.Single(r => r.UserId == approved.Id).Message.ShouldBe("Hi");

        (await owner.Client.PostAsync(Url($"{requestsUrl}/{pending.Single(r => r.UserId == approved.Id).Id}/approve"), null))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await owner.Client.PostAsync(Url($"{requestsUrl}/{pending.Single(r => r.UserId == rejected.Id).Id}/reject"), null))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await approved.Client.GetFromJsonAsync<CommunityResponse>(Url($"/api/communities/{community.Id}")))?.MyRole.ShouldBe(MembershipRoles.Member);
        (await rejected.Client.GetAsync(Url($"/api/communities/{community.Id}"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await factory.CountNotificationsAsync(approved.Id, "community.join.approved")).ShouldBe(1);
        (await factory.CountNotificationsAsync(rejected.Id, "community.join.rejected")).ShouldBe(1);
        (await factory.CountNotificationsAsync(owner.Id, "community.join.requested")).ShouldBe(2);
    }

    [Fact]
    public async Task Public_communities_take_no_join_requests()
    {
        using var owner = await NewPersonAsync();
        using var user = await NewPersonAsync();
        var community = await CreateCommunityAsync(owner, CommunityVisibilities.Public);

        using var response = await user.Client.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/join-requests"), new CreateJoinRequestRequest(null));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Owner_changes_roles_and_removes_members_but_the_last_owner_stays()
    {
        using var owner = await NewPersonAsync();
        using var member = await NewPersonAsync();
        var community = await CreateCommunityAsync(owner, CommunityVisibilities.Public);
        (await member.Client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var members = Url($"/api/communities/{community.Id}/members");

        using var toGuestWithoutExpiry = await owner.Client.PutAsJsonAsync(
            Url($"{members}/{member.Id}/role"), new ChangeRoleRequest(MembershipRoles.Guest, null));
        using var toModerator = await owner.Client.PutAsJsonAsync(Url($"{members}/{member.Id}/role"), new ChangeRoleRequest(MembershipRoles.Moderator, null));
        using var ownerStepsDown = await owner.Client.PutAsJsonAsync(Url($"{members}/{owner.Id}/role"), new ChangeRoleRequest(MembershipRoles.Member, null));
        using var moderatorChangesRole = await member.Client.PutAsJsonAsync(
            Url($"{members}/{owner.Id}/role"), new ChangeRoleRequest(MembershipRoles.Member, null));
        using var moderatorRemovesOwner = await member.Client.DeleteAsync(Url($"{members}/{owner.Id}"));
        using var ownerLeaves = await owner.Client.PostAsync(Url($"/api/communities/{community.Id}/leave"), null);

        toGuestWithoutExpiry.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        toModerator.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ownerStepsDown.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        moderatorChangesRole.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        moderatorRemovesOwner.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ownerLeaves.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await owner.Client.DeleteAsync(Url($"{members}/{member.Id}"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await MembersAsync(owner, community.Id)).Items.Select(m => m.UserId).ShouldBe([owner.Id]);
        (await factory.CountNotificationsAsync(member.Id, "community.member.removed")).ShouldBe(1);
    }

    [Fact]
    public async Task Members_leave_on_their_own()
    {
        using var owner = await NewPersonAsync();
        using var member = await NewPersonAsync();
        var community = await CreateCommunityAsync(owner, CommunityVisibilities.Public);
        (await member.Client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await member.Client.PostAsync(Url($"/api/communities/{community.Id}/leave"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await member.Client.GetFromJsonAsync<CommunityResponse>(Url($"/api/communities/{community.Id}")))?.MyRole.ShouldBeNull();
    }

    [Fact]
    public async Task Member_list_is_searchable_and_paged()
    {
        using var owner = await NewPersonAsync();
        var community = await CreateCommunityAsync(owner, CommunityVisibilities.Public);
        var people = new List<Person>();
        for (var i = 0; i < 4; i++)
        {
            var person = await NewPersonAsync();
            people.Add(person);
            (await person.Client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var firstPage = await MembersAsync(owner, community.Id, "?page=1&pageSize=2");
        var thirdPage = await MembersAsync(owner, community.Id, "?page=3&pageSize=2");
        var search = await MembersAsync(owner, community.Id, $"?search={people[2].Email[..12]}");

        firstPage.Total.ShouldBe(5);
        firstPage.Items.Count.ShouldBe(2);
        thirdPage.Items.Count.ShouldBe(1);
        search.Items.ShouldHaveSingleItem().UserId.ShouldBe(people[2].Id);
        people.ForEach(p => p.Dispose());
    }

    [Fact]
    public async Task Users_are_found_by_name_or_email_for_invitations()
    {
        using var searcher = await NewPersonAsync();
        using var target = await NewPersonAsync();

        var found = (await searcher.Client.GetFromJsonAsync<List<UserSummaryResponse>>(Url($"/api/users?search={target.Email[..14]}"))).ShouldNotBeNull();
        var tooShort = (await searcher.Client.GetFromJsonAsync<List<UserSummaryResponse>>(Url("/api/users?search=a"))).ShouldNotBeNull();

        found.ShouldHaveSingleItem().Id.ShouldBe(target.Id);
        tooShort.ShouldBeEmpty();
    }
}
