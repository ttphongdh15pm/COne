using System.Net;
using Bunit;
using COne.Contracts.Communities;
using COne.Web.Api;
using COne.Web.Components.Pages.Communities;
using COne.Web.Localization;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Communities;

public sealed class ChannelPagesTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly COne.Web.Tests.Support.FakeFeedEvents _feed = new();
    private readonly TestCulture _culture;

    public ChannelPagesTests()
    {
        _culture = new TestCulture("en");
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

    private CommunityResponse Community(string? role)
    {
        var community = FakeConeApiClient.Sample("Team", role);
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, community);
        return community;
    }

    private IRenderedComponent<ChannelManager> RenderManager(CommunityResponse community)
    {
        var page = _context.Render<ChannelManager>(p => p.Add(c => c.CommunityId, community.Id));
        page.WaitForAssertion(() => page.Find("#add-channel"));
        return page;
    }

    [Fact]
    public void Detail_lists_channels_with_the_default_one_translated()
    {
        using var vietnamese = new TestCulture("vi");
        var community = Community("Member");
        _api.Channels.Add(FakeConeApiClient.General());
        _api.Channels.Add(new ChannelResponse(Guid.CreateVersion7(), "News", false, true, 1, false));

        var page = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, community.Id));

        page.WaitForAssertion(() => page.Find("#channel-list").TextContent.ShouldContain("Chung"));
        page.Find("#channel-list").TextContent.ShouldContain("News");
        page.Find("#channel-list").TextContent.ShouldNotContain("General");
        page.FindAll("#manage-channels").ShouldBeEmpty();
    }

    [Fact]
    public void Detail_offers_channel_management_to_moderators()
    {
        var community = Community("Moderator");

        var page = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, community.Id));

        page.WaitForAssertion(() => page.Find("#manage-channels"));
        page.FindAll("#community-settings").ShouldBeEmpty();
    }

    [Fact]
    public void Manager_adds_a_channel()
    {
        _api.Channels.Add(FakeConeApiClient.General());
        var page = RenderManager(Community("Owner"));

        page.Find("#new-channel-name").Change("Releases");
        page.Find("#add-channel").Click();

        page.WaitForAssertion(() => page.Find("#channels-message").TextContent.ShouldContain("Channel added"));
        page.Find("#channel-name-1").GetAttribute("value").ShouldBe("Releases");
    }

    [Fact]
    public void Manager_explains_a_duplicate_name()
    {
        _api.ChannelStatus = HttpStatusCode.Conflict;
        var page = RenderManager(Community("Moderator"));

        page.Find("#new-channel-name").Change("General");
        page.Find("#add-channel").Click();

        page.WaitForAssertion(() => page.Find("#channels-message").TextContent.ShouldContain("already exists"));
    }

    [Fact]
    public void Manager_saves_the_default_channel_under_its_stored_name()
    {
        _api.Channels.Add(FakeConeApiClient.General());
        var page = RenderManager(Community("Owner"));

        page.Find("#channel-save-0").Click();

        page.WaitForAssertion(() => _api.ChannelUpdate.ShouldNotBeNull());
        var update = _api.ChannelUpdate;
        update.ShouldNotBeNull();
        update.Name.ShouldBe(ChannelNames.Default);
    }

    [Fact]
    public void Manager_renames_a_channel()
    {
        _api.Channels.Add(FakeConeApiClient.General());
        _api.Channels.Add(new ChannelResponse(Guid.CreateVersion7(), "News", false, false, 1, false));
        var page = RenderManager(Community("Owner"));

        page.Find("#channel-name-1").Change("Releases");
        page.Find("#channel-save-1").Click();

        page.WaitForAssertion(() => page.Find("#channels-message").TextContent.ShouldContain("saved"));
        _api.ChannelUpdate.ShouldNotBeNull();
        _api.ChannelUpdate.Name.ShouldBe("Releases");
    }

    [Fact]
    public void Manager_moves_a_channel_up()
    {
        var general = FakeConeApiClient.General();
        var news = new ChannelResponse(Guid.CreateVersion7(), "News", false, false, 1, false);
        _api.Channels.AddRange([general, news]);
        var page = RenderManager(Community("Owner"));

        page.Find("#channel-up-1").Click();

        page.WaitForAssertion(() => _api.Reordered.ShouldBe([news.Id, general.Id]));
        page.WaitForAssertion(() => page.Find("#channel-name-0").GetAttribute("value").ShouldBe("News"));
    }

    [Fact]
    public void Manager_archives_regular_channels_but_not_the_default()
    {
        _api.Channels.Add(FakeConeApiClient.General());
        _api.Channels.Add(new ChannelResponse(Guid.CreateVersion7(), "Old", false, false, 1, false));
        var page = RenderManager(Community("Owner"));

        page.FindAll("#channel-archive-0").ShouldBeEmpty();
        page.Find("#channel-archive-1").Click();

        page.WaitForAssertion(() => page.Find("#channel-restore-1"));
    }

    [Fact]
    public void Manager_is_closed_to_members()
    {
        var page = _context.Render<ChannelManager>(p => p.Add(c => c.CommunityId, Community("Member").Id));

        page.WaitForAssertion(() => page.Find("#community-not-found"));
        page.FindAll("#add-channel").ShouldBeEmpty();
    }
}
