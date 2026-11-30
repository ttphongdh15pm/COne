using Bunit;
using COne.Contracts.Posts;
using COne.Web.Api;
using COne.Web.Components.Communities;
using COne.Web.Components.Pages;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using COne.Web.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Posts;

/// <summary>CT-035: the home feed across the user's communities.</summary>
public sealed class HomeFeedTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly FakeFeedEvents _feed = new();
    private readonly TestCulture _culture = new("en");

    public HomeFeedTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
        _context.Services.AddSingleton<IConeApiClient>(_api);
        _context.Services.AddSingleton<IFeedEvents>(_feed);
        _context.Services.AddSingleton(TimeProvider.System);
        _context.AddAuthorization().SetAuthorized("Lan Pham");
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    private static PostResponse Post(string title, string community, string importance = PostImportances.Normal) =>
        FakeConeApiClient.SamplePost(title, PostStatuses.Published) with { CommunityName = community, Importance = importance };

    [Fact]
    public void Home_lists_posts_of_several_communities_with_their_names_and_links()
    {
        var hr = Post("Holiday schedule", "HR");
        var it = Post("VPN maintenance", "IT Support");
        _api.Posts.AddRange([hr, it]);

        var page = _context.Render<Home>();

        page.WaitForAssertion(() => page.FindAll(".post-card").Count.ShouldBe(2));
        var community = page.Find($"#post-{hr.Id} .post-community");
        community.TextContent.ShouldContain("HR");
        community.GetAttribute("href").ShouldBe($"communities/{hr.CommunityId}");
        page.Find($"#post-{it.Id} .post-title-link").GetAttribute("href").ShouldBe($"communities/{it.CommunityId}/posts/{it.Id}");
        _api.HomeFeedRequests.ShouldBe([false]);
        _feed.Subscribed.ShouldBeEmpty();
    }

    [Fact]
    public void Home_filters_important_posts_and_shows_the_unread_badge()
    {
        _api.Posts.AddRange([Post("Lunch menu", "Canteen"), Post("Fire drill", "Safety", PostImportances.Urgent)]);
        _api.UnreadImportantHome = 2;

        var page = _context.Render<Home>();
        page.WaitForAssertion(() => page.FindAll(".post-card").Count.ShouldBe(2));
        page.Find("#unread-important").TextContent.ShouldContain("2");

        page.Find("#filter-important").Click();

        page.WaitForAssertion(() => page.FindAll(".post-card").ShouldHaveSingleItem().TextContent.ShouldContain("Fire drill"));
        page.Find("#filter-important").GetAttribute("aria-pressed").ShouldBe("true");
        _api.HomeFeedRequests.ShouldBe([false, true]);
    }

    [Fact]
    public void The_feed_without_a_community_never_offers_pinning()
    {
        var post = Post("Holiday schedule", "HR");
        _api.Posts.Add(post);

        var feed = _context.Render<COne.Web.Components.Posts.PostFeed>(p => p.Add(f => f.CanPin, true));

        feed.WaitForAssertion(() => feed.Find($"#post-{post.Id}"));
        feed.FindAll(".post-pin").ShouldBeEmpty();
        feed.Find(".post-community").TextContent.ShouldContain("HR");
    }

    [Fact]
    public void Home_says_when_there_is_nothing_yet()
    {
        var page = _context.Render<Home>();

        page.WaitForAssertion(() => page.Find("#no-posts"));
        page.FindAll("#unread-important").ShouldBeEmpty();
    }

    [Fact]
    public void Confirming_from_home_goes_to_the_posts_own_community_and_recounts_the_badge()
    {
        var post = Post("Policy update", "HR", PostImportances.Urgent) with { RequiresReadConfirmation = true };
        _api.Posts.Add(post);
        _api.UnreadImportantHome = 1;
        var page = _context.Render<Home>();
        page.WaitForAssertion(() => page.Find(".post-confirm"));
        page.Find("#unread-important");

        _api.UnreadImportantHome = 0;
        page.Find(".post-confirm").Click();

        page.WaitForAssertion(() => _api.ConfirmedPosts.ShouldBe([(post.CommunityId, post.Id)]));
        page.WaitForAssertion(() => page.FindAll("#unread-important").ShouldBeEmpty()); // The badge is counted again.
    }
}
