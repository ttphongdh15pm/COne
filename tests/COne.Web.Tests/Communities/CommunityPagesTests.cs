using System.Net;
using Bunit;
using COne.Contracts.Communities;
using COne.Web.Api;
using COne.Web.Components.Pages.Communities;
using COne.Web.Localization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Communities;

public sealed class CommunityPagesTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly COne.Web.Tests.Support.FakeFeedEvents _feed = new();
    private readonly TestCulture _culture = new("en");

    public CommunityPagesTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
        _context.Services.AddSingleton<IConeApiClient>(_api);
        _context.Services.AddSingleton<IFeedEvents>(_feed);
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    private NavigationManager Navigation => _context.Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void List_separates_my_communities_from_the_rest()
    {
        _api.Directory.Add(FakeConeApiClient.Sample("Platform", "Owner"));
        _api.Directory.Add(FakeConeApiClient.Sample("Book club", null));

        var page = _context.Render<CommunityList>();

        page.WaitForAssertion(() => page.Find("#my-communities").TextContent.ShouldContain("Platform"));
        page.Find("#my-communities").TextContent.ShouldNotContain("Book club");
        page.Find("#discover-communities").TextContent.ShouldContain("Book club");
        page.Find("#my-communities").TextContent.ShouldContain("Owner");
    }

    [Fact]
    public void List_shows_an_empty_state()
    {
        var page = _context.Render<CommunityList>();

        page.WaitForAssertion(() => page.Find("#no-communities").TextContent.ShouldContain("no communities"));
    }

    [Fact]
    public void Create_sends_the_form_and_opens_the_new_community()
    {
        var page = _context.Render<CommunityCreate>();

        page.Find("#community-name").Change("Platform Team");
        page.Find("form").Submit();

        page.WaitForAssertion(() => _api.Created.ShouldNotBeNull());
        var created = _api.Created;
        created.ShouldNotBeNull();
        created.Name.ShouldBe("Platform Team");
        created.Visibility.ShouldBe(CommunityVisibilities.Private);
        Navigation.Uri.ShouldContain("/communities/");
        Navigation.Uri.ShouldNotEndWith("/new");
    }

    [Fact]
    public void Create_explains_the_limit()
    {
        _api.CreateResult = new ApiResult<CommunityResponse>(HttpStatusCode.Conflict, null);
        var page = _context.Render<CommunityCreate>();

        page.Find("#community-name").Change("Sixth");
        page.Find("form").Submit();

        page.WaitForAssertion(() => page.Find("#create-error").TextContent.ShouldContain("maximum number of communities"));
    }

    [Fact]
    public void Create_requires_a_name()
    {
        var page = _context.Render<CommunityCreate>();

        page.Find("form").Submit();

        _api.Created.ShouldBeNull();
        page.Markup.ShouldContain("Enter a name.");
    }

    [Fact]
    public void Detail_lets_outsiders_join_a_public_community()
    {
        var community = FakeConeApiClient.Sample("Open", null, CommunityVisibilities.Public);
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, community);

        var page = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, community.Id));
        page.WaitForAssertion(() => page.Find("#join-community"));
        page.FindAll("#community-settings").ShouldBeEmpty();

        page.Find("#join-community").Click();

        page.WaitForAssertion(() => page.FindAll("#join-community").ShouldBeEmpty());
        _api.Joined.ShouldBeTrue();
        page.Markup.ShouldContain("Member");
    }

    [Fact]
    public void Detail_offers_settings_to_the_owner_only()
    {
        var community = FakeConeApiClient.Sample("Mine", "Owner", CommunityVisibilities.Private);
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, community);

        var page = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, community.Id));

        page.WaitForAssertion(() => page.Find("#community-settings"));
        page.FindAll("#join-community").ShouldBeEmpty();
    }

    [Fact]
    public void Detail_does_not_offer_join_for_private_communities()
    {
        var community = FakeConeApiClient.Sample("Closed", null, CommunityVisibilities.Private);
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, community);

        var page = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, community.Id));

        page.WaitForAssertion(() => page.Find("#not-member"));
        page.FindAll("#join-community").ShouldBeEmpty();
    }

    [Fact]
    public void Detail_shows_not_found()
    {
        var page = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, Guid.CreateVersion7()));

        page.WaitForAssertion(() => page.Find("#community-not-found"));
    }

    [Fact]
    public void Settings_save_changes_and_archive()
    {
        var community = FakeConeApiClient.Sample("Mine", "Owner", CommunityVisibilities.Private);
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, community);
        var page = _context.Render<CommunitySettings>(p => p.Add(c => c.CommunityId, community.Id));
        page.WaitForAssertion(() => page.Find("#community-name"));

        page.Find("#community-name").Change("Renamed");
        page.Find("form").Submit();
        page.WaitForAssertion(() => page.Find("#settings-message").TextContent.ShouldContain("saved"));
        _api.Updated.ShouldNotBeNull();
        _api.Updated.Name.ShouldBe("Renamed");

        page.Find("#archive-community").Click();
        page.WaitForAssertion(() => page.Find("#restore-community"));
        _api.Archived.ShouldBe(true);
    }

    [Fact]
    public void Settings_are_closed_to_non_owners()
    {
        var community = FakeConeApiClient.Sample("Theirs", "Member");
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, community);

        var page = _context.Render<CommunitySettings>(p => p.Add(c => c.CommunityId, community.Id));

        page.WaitForAssertion(() => page.Find("#community-not-found"));
        page.FindAll("form").ShouldBeEmpty();
    }
}
