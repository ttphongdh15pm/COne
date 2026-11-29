using Bunit;
using COne.Web.Api;
using COne.Web.Components.RichText;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.RichText;

public sealed class LinkPreviewsTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly TestCulture _culture = new("en");

    public LinkPreviewsTests()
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

    [Fact]
    public void Comments_show_the_titles_of_linked_pages()
    {
        _api.LinkTitles["https://wiki.test/a?x=1&y=2"] = "Team wiki";
        const string html = "<p><a href=\"https://wiki.test/a?x=1&amp;y=2\">wiki</a> and <a href=\"https://dead.test/\">dead</a></p>";

        var view = _context.Render<RichTextView>(p => p.Add(v => v.Html, html).Add(v => v.ShowLinkPreviews, true));

        view.WaitForAssertion(() => view.Find(".link-preview-title").TextContent.ShouldBe("Team wiki"));
        view.FindAll(".link-preview").Count.ShouldBe(1);
        view.Find(".link-preview").GetAttribute("rel").ShouldBe("noopener noreferrer nofollow");
        view.Find(".link-preview-host").TextContent.ShouldBe("wiki.test");
    }

    [Fact]
    public void Announcements_do_not_ask_for_previews()
    {
        _context.Render<RichTextView>(p => p.Add(v => v.Html, "<p><a href=\"https://wiki.test/\">x</a></p>"));

        _api.PreviewRequests.ShouldBeEmpty();
    }

    [Fact]
    public void Text_without_links_makes_no_request()
    {
        _context.Render<RichTextView>(p => p.Add(v => v.Html, "<p>Hi</p>").Add(v => v.ShowLinkPreviews, true));

        _api.PreviewRequests.ShouldBeEmpty();
    }

    [Fact]
    public void LinkFinder_keeps_web_links_in_order_without_duplicates()
    {
        const string html = "<a href=\"https://a.test/\">1</a><a href=\"mailto:x@y.test\">m</a><a href=\"https://a.test/\">2</a>"
            + "<a href=\"http://b.test/\">3</a><a href=\"https://c.test/\">4</a><a href=\"https://d.test/\">5</a>";

        LinkFinder.Find(html, 3).ShouldBe(["https://a.test/", "http://b.test/", "https://c.test/"]);
        LinkFinder.Find(null, 3).ShouldBeEmpty();
    }
}
