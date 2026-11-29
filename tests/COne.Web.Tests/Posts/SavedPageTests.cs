using Bunit;
using COne.Contracts.Posts;
using COne.Web.Api;
using COne.Web.Components.Pages;
using COne.Web.Components.Posts;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Posts;

public sealed class SavedPageTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly TestCulture _culture = new("en");

    public SavedPageTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
        _context.Services.AddSingleton<IConeApiClient>(_api);
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    private IRenderedComponent<Saved> RenderPage()
    {
        var page = _context.Render<Saved>();
        page.WaitForAssertion(() => page.FindAll(".saved-item, #saved-empty").Count.ShouldBeGreaterThan(0));
        return page;
    }

    [Fact]
    public void Saved_items_are_grouped_by_type_and_link_to_the_post()
    {
        var item = FakeConeApiClient.SampleSaved("Holiday schedule", PostImportances.Urgent);
        _api.SavedItems.Add(item);

        var page = RenderPage();

        page.Find("#saved-post h2").TextContent.ShouldBe("Announcements");
        page.Find(".saved-title").GetAttribute("href").ShouldEndWith($"communities/{item.CommunityId}/posts/{item.TargetId}");
        page.Find(".saved-item").TextContent.ShouldContain("Urgent");
    }

    [Fact]
    public async Task Search_asks_the_api_again()
    {
        _api.SavedItems.Add(FakeConeApiClient.SampleSaved("Holiday schedule"));
        _api.SavedItems.Add(FakeConeApiClient.SampleSaved("Parking rules"));
        var page = RenderPage();
        var box = page.FindComponent<Radzen.Blazor.RadzenTextBox>();

        await page.InvokeAsync(() => box.Instance.ValueChanged.InvokeAsync("park"));

        page.WaitForAssertion(() => page.FindAll(".saved-item").ShouldHaveSingleItem().TextContent.ShouldContain("Parking rules"));
        _api.BookmarkSearch.ShouldBe("park");
    }

    [Fact]
    public void Removing_takes_the_item_off_the_list()
    {
        var item = FakeConeApiClient.SampleSaved("Holiday schedule");
        _api.SavedItems.Add(item);
        var page = RenderPage();

        page.Find(".saved-remove").Click();

        page.WaitForAssertion(() => page.FindAll(".saved-item").ShouldBeEmpty());
        _api.SavedChanges.ShouldBe([(item.TargetId, false)]);
    }

    [Fact]
    public void An_empty_list_explains_how_to_save()
    {
        var page = RenderPage();

        page.Find("#saved-empty").TextContent.ShouldContain("Nothing saved yet");
    }

    [Fact]
    public void The_save_button_on_a_post_toggles_the_bookmark()
    {
        var post = FakeConeApiClient.SamplePost("Holiday schedule", PostStatuses.Published) with { SavedByMe = false };
        var card = _context.Render<PostCard>(p => p.Add(c => c.Post, post));

        card.Find(".post-save").Click();
        card.WaitForAssertion(() => card.Find(".post-save").GetAttribute("aria-pressed").ShouldBe("true"));
        card.Find(".post-save").Click();

        card.WaitForAssertion(() => card.Find(".post-save").GetAttribute("aria-pressed").ShouldBe("false"));
        _api.SavedChanges.ShouldBe([(post.Id, true), (post.Id, false)]);
    }

    [Fact]
    public void Drafts_have_no_save_button()
    {
        var card = _context.Render<PostCard>(p => p.Add(c => c.Post, FakeConeApiClient.SamplePost("Draft", PostStatuses.Draft)));

        card.FindAll(".post-save").ShouldBeEmpty();
    }
}
