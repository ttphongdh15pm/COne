using System.Net;
using Bunit;
using COne.Contracts.Communities;
using COne.Contracts.Users;
using COne.Web.Api;
using COne.Web.Components.Communities;
using COne.Web.Components.Pages.Communities;
using COne.Web.Localization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;

namespace COne.Web.Tests.Communities;

public sealed class MemberPagesTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly COne.Web.Tests.Support.FakeFeedEvents _feed = new();
    private readonly TestCulture _culture;
    private readonly MeResponse _me = new(Guid.CreateVersion7(), "me@tma.com.vn", "Me", "en", "Asia/Ho_Chi_Minh");

    public MemberPagesTests()
    {
        _culture = new TestCulture("en");
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
        _context.Services.AddSingleton<IConeApiClient>(_api);
        _context.Services.AddSingleton<IFeedEvents>(_feed);
        _api.Me = _me;
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    private CommunityResponse Community(string? role, string visibility = CommunityVisibilities.Private)
    {
        var community = FakeConeApiClient.Sample("Team", role, visibility);
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, community);
        return community;
    }

    private IRenderedComponent<CommunityMembers> RenderMembers(string role)
    {
        var community = Community(role);
        var page = _context.Render<CommunityMembers>(p => p.Add(c => c.CommunityId, community.Id));
        page.WaitForAssertion(() => page.Find("#member-list"));
        return page;
    }

    [Fact]
    public void List_shows_invitations_and_accepts_them()
    {
        var invitation = new MyInvitationResponse(Guid.CreateVersion7(), Guid.CreateVersion7(), "Design", "Moderator", null, "Lan", DateTimeOffset.UnixEpoch);
        _api.MyInvitations.Add(invitation);

        var page = _context.Render<CommunityList>();
        page.WaitForAssertion(() => page.Find("#my-invitations").TextContent.ShouldContain("Lan invited you to Design as Moderator"));
        page.Find("#accept-invitation-0").Click();

        page.WaitForAssertion(() => page.Find("#communities-message").TextContent.ShouldContain("accepted"));
        _api.Calls.ShouldContain($"accept:{invitation.Id}");
        page.FindAll("#my-invitations").ShouldBeEmpty();
    }

    [Fact]
    public void List_lets_outsiders_ask_to_join_private_communities()
    {
        var community = FakeConeApiClient.Sample("Closed", null, CommunityVisibilities.Private);
        _api.Directory.Add(community);
        _api.Directory.Add(FakeConeApiClient.Sample("Open", null, CommunityVisibilities.Public));

        var page = _context.Render<CommunityList>();
        page.WaitForAssertion(() => page.FindAll(".request-join").Count.ShouldBe(1));
        page.Find(".request-join").Click();

        page.WaitForAssertion(() => page.Find(".join-request-pending"));
        _api.Calls.ShouldContain($"request:{community.Id}");
        page.FindAll(".request-join").ShouldBeEmpty();
    }

    [Fact]
    public void Members_see_the_list_without_management()
    {
        _api.Members.Add(FakeConeApiClient.SampleMember("An Nguyen", "Owner"));
        _api.Members.Add(FakeConeApiClient.SampleMember("Binh Tran", "Member"));

        var page = RenderMembers("Member");

        page.Find("#member-list").TextContent.ShouldContain("An Nguyen");
        page.Find("#member-list").TextContent.ShouldContain("Binh Tran");
        page.FindAll("#invite-submit").ShouldBeEmpty();
        page.FindAll("[id^=remove-member]").ShouldBeEmpty();
        page.FindAll("[id^=member-role]").ShouldBeEmpty();
    }

    [Fact]
    public void Search_filters_the_member_list()
    {
        _api.Members.Add(FakeConeApiClient.SampleMember("An Nguyen", "Owner"));
        _api.Members.Add(FakeConeApiClient.SampleMember("Binh Tran", "Member"));
        var page = RenderMembers("Member");

        page.Find("#member-search").Change("binh");
        page.Find("#member-search-submit").Click();

        page.WaitForAssertion(() => page.Find("#member-list").TextContent.ShouldNotContain("An Nguyen"));
        _api.MemberSearch.ShouldBe("binh");
    }

    [Fact]
    public void Pager_appears_for_long_lists()
    {
        for (var i = 0; i < 25; i++)
        {
            _api.Members.Add(FakeConeApiClient.SampleMember($"Person {i:00}", "Member"));
        }

        var page = RenderMembers("Member");

        page.FindAll("#member-list > *").Count.ShouldBe(20);
        page.FindComponents<RadzenPager>().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Owner_changes_a_role()
    {
        var member = FakeConeApiClient.SampleMember("Binh Tran", "Member");
        _api.Members.Add(member);
        var page = RenderMembers("Owner");

        // The last drop-down is the member row's role; the first one belongs to the invite panel.
        var dropDown = page.FindComponents<RadzenDropDown<string>>()[^1];
        await page.InvokeAsync(() => dropDown.Instance.ValueChanged.InvokeAsync("Moderator"));
        page.Find("#save-role-0").Click();

        page.WaitForAssertion(() => _api.Calls.ShouldContain($"role:{member.UserId}:Moderator"));
        page.WaitForAssertion(() => page.Find("#members-message").TextContent.ShouldContain("saved"));
    }

    [Fact]
    public void Removing_asks_for_confirmation()
    {
        var member = FakeConeApiClient.SampleMember("Binh Tran", "Member");
        _api.Members.Add(member);
        var page = RenderMembers("Moderator");

        page.Find("#remove-member-0").Click();
        _api.Calls.ShouldBeEmpty();
        page.Find("#remove-confirm-0").Click();

        page.WaitForAssertion(() => _api.Calls.ShouldContain($"remove:{member.UserId}"));
        page.WaitForAssertion(() => page.Find("#member-list").TextContent.ShouldNotContain("Binh Tran"));
    }

    [Fact]
    public void Moderators_cannot_remove_owners_or_themselves()
    {
        _api.Members.Add(FakeConeApiClient.SampleMember("An Nguyen", "Owner"));
        _api.Members.Add(new MemberResponse(_me.Id, "Me", _me.Email, "Moderator", null, DateTimeOffset.UnixEpoch));

        var page = RenderMembers("Moderator");

        page.FindAll("[id^=remove-member]").ShouldBeEmpty();
    }

    [Fact]
    public void Managers_invite_found_people_and_see_who_has_no_account()
    {
        _api.People.Add(new UserSummaryResponse(Guid.CreateVersion7(), "Chi Le", "chi.le@tma.com.vn"));
        var page = RenderMembers("Moderator");

        page.Find("#user-search").Change("chi");
        page.Find("#user-search-submit").Click();
        page.WaitForAssertion(() => page.Find("#user-result-0"));
        page.Find("#user-result-0").Click();
        page.WaitForAssertion(() => page.Find("#invite-emails").OuterHtml.ShouldContain("chi.le@tma.com.vn"));
        page.Find("#invite-emails").Change("chi.le@tma.com.vn\nghost@tma.com.vn");
        page.Find("#invite-submit").Click();

        page.WaitForAssertion(() => page.Find("#invite-result").TextContent.ShouldContain("Invited: chi.le@tma.com.vn"));
        page.Find("#invite-result").TextContent.ShouldContain("No account: ghost@tma.com.vn");
        var invitation = _api.Invitation.ShouldNotBeNull();
        invitation.Role.ShouldBe(MembershipRoles.Member);
        invitation.ExpiresAt.ShouldBeNull();
    }

    [Fact]
    public void Moderators_may_only_invite_members_and_guests()
    {
        MemberRoles.Invitable(MembershipRoles.Moderator).ShouldBe([MembershipRoles.Member, MembershipRoles.Guest]);
        MemberRoles.Invitable(MembershipRoles.Owner).ShouldContain(MembershipRoles.Moderator);
        MemberRoles.Invitable(MembershipRoles.Member).ShouldBeEmpty();
    }

    [Fact]
    public void Guest_expiry_ends_with_the_chosen_day_in_the_users_time_zone()
    {
        var expiry = MemberRoles.GuestExpiry(new DateTime(2026, 12, 31), "Asia/Ho_Chi_Minh");

        expiry.ShouldBe(new DateTimeOffset(2026, 12, 31, 17, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Managers_approve_join_requests_and_cancel_invitations()
    {
        var request = new JoinRequestResponse(Guid.CreateVersion7(), Guid.CreateVersion7(), "Dung Pham", "dung@tma.com.vn", "Hello", DateTimeOffset.UnixEpoch);
        var invitation = new InvitationResponse(Guid.CreateVersion7(), Guid.CreateVersion7(), "Em Vo", "em@tma.com.vn", "Member", null, DateTimeOffset.UnixEpoch);
        _api.JoinRequests.Add(request);
        _api.PendingInvitations.Add(invitation);
        var page = RenderMembers("Owner");

        page.Find("#join-requests").TextContent.ShouldContain("Hello");
        page.Find("#approve-request-0").Click();
        page.WaitForAssertion(() => page.FindAll("#join-requests").ShouldBeEmpty());
        page.Find("#cancel-invitation-0").Click();
        page.WaitForAssertion(() => page.FindAll("#pending-invitations").ShouldBeEmpty());

        _api.Calls.ShouldBe([$"approve:{request.Id}", $"cancel:{invitation.Id}"]);
    }

    [Fact]
    public void Leaving_asks_for_confirmation_and_explains_the_last_owner_rule()
    {
        var community = Community("Owner");
        _api.StatusToReturn = HttpStatusCode.Conflict;
        var page = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, community.Id));
        page.WaitForAssertion(() => page.Find("#leave-community"));

        page.Find("#leave-community").Click();
        page.Find("#leave-confirm").Click();

        page.WaitForAssertion(() => page.Find("#leave-error").TextContent.ShouldContain("only owner"));
    }

    [Fact]
    public void Leaving_returns_to_the_list()
    {
        var community = Community("Member");
        var page = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, community.Id));
        page.WaitForAssertion(() => page.Find("#leave-community"));

        page.Find("#leave-community").Click();
        page.Find("#leave-confirm").Click();

        page.WaitForAssertion(() => _context.Services.GetRequiredService<NavigationManager>().Uri.ShouldEndWith("/communities"));
    }
}
