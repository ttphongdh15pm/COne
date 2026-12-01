using System.Net;
using System.Text.RegularExpressions;
using Bunit;
using COne.Contracts.Communities;
using COne.Contracts.Moderation;
using COne.Contracts.Posts;
using COne.Contracts.Users;
using COne.Web.Api;
using COne.Web.Components.Communities;
using COne.Web.Components.Layout;
using COne.Web.Components.Pages;
using COne.Web.Components.Pages.Admin;
using COne.Web.Components.Pages.Communities;
using COne.Web.Components.Pages.Moderation;
using COne.Web.Components.Pages.Posts;
using COne.Web.Components.Posts;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using COne.Web.Tests.Support;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Accessibility;

/// <summary>CT-109 (NFR-08): the main pages, rendered with sample data, pass <see cref="AccessibilityChecker"/>.</summary>
public sealed class PageAccessibilityTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly TestCulture _culture = new("en");
    private readonly CommunityResponse _community = FakeConeApiClient.Sample("Team", MembershipRoles.Owner);
    private readonly ChannelResponse _general = new(Guid.CreateVersion7(), ChannelNames.Default, true, false, 0, false);

    public PageAccessibilityTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
        _context.Services.AddSingleton<IConeApiClient>(_api);
        _context.Services.AddSingleton<IFeedEvents>(new FakeFeedEvents());
        _context.Services.AddSingleton(TimeProvider.System);
        _context.Services.AddSingleton<AntiforgeryStateProvider>(new NoAntiforgery());
        var auth = _context.AddAuthorization();
        auth.SetAuthorized("Lan Pham");
        auth.SetClaims(new System.Security.Claims.Claim("name", "Lan Pham"));

        _api.Me = new MeResponse(Guid.CreateVersion7(), "lan@tma.com.vn", "Lan Pham", "en", "Asia/Ho_Chi_Minh");
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, _community);
        _api.Directory.Add(_community);
        _api.Channels.Add(_general);
        var urgent = FakeConeApiClient.SamplePost("Fire drill", PostStatuses.Published) with
        {
            CommunityId = _community.Id,
            ChannelId = _general.Id,
            Importance = PostImportances.Urgent,
            RequiresReadConfirmation = true,
            CommunityName = _community.Name,
            CanReport = true,
        };
        var important = FakeConeApiClient.SamplePost("Holiday schedule", PostStatuses.Published) with
        {
            CommunityId = _community.Id,
            ChannelId = _general.Id,
            Importance = PostImportances.Important,
            CommunityName = _community.Name,
        };
        _api.Posts.AddRange([urgent, important]);
        _api.CommentList = new CommentListResponse(urgent.Id, true, true, true, 1, [FakeConeApiClient.SampleComment("Binh", "<p>Thanks</p>")], true);
        _api.Members.Add(FakeConeApiClient.SampleMember("Binh Tran", MembershipRoles.Member));
        _api.SavedItems.Add(FakeConeApiClient.SampleSaved("Holiday schedule"));
        _api.AdminUsers.Add(new AdminUserResponse(Guid.NewGuid().ToString("D"), "binh", "binh@tma.com.vn", "Binh Tran", UserStatuses.Active, false, true, false));
        _api.ReportQueue.Add(new ReportQueueItemResponse(
            ReportTargets.Post, urgent.Id, urgent.Id, "Fire drill", null, Guid.CreateVersion7(), "An Nguyen", false, 1,
            [new ReportReasonCount(ReportReasons.Spam, 1)], ["Looks like spam"], DateTimeOffset.UnixEpoch));
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    public static TheoryData<string> Pages =>
    [
        "home", "communities", "community", "members", "channels", "settings", "composer", "post", "saved", "admin-users", "reports",
        "denied",
    ];

    [Theory]
    [MemberData(nameof(Pages))]
    public void Main_pages_pass_the_accessibility_checks(string page)
    {
        var post = _api.Posts[0];
        var problems = page switch
        {
            "home" => Problems(_context.Render<Home>(), ".post-card"),
            "communities" => Problems(_context.Render<CommunityList>(), "#my-communities"),
            "community" => Problems(_context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, _community.Id)), ".post-card"),
            "members" => Problems(_context.Render<CommunityMembers>(p => p.Add(c => c.CommunityId, _community.Id)), "#member-0"),
            "channels" => Problems(_context.Render<ChannelManager>(p => p.Add(c => c.CommunityId, _community.Id)), "h1"),
            "settings" => Problems(_context.Render<CommunitySettings>(p => p.Add(c => c.CommunityId, _community.Id)), "h1"),
            "composer" => Problems(_context.Render<PostComposer>(p => p.Add(c => c.CommunityId, _community.Id)), "#post-title"),
            "post" => Problems(_context.Render<PostDetail>(p => p.Add(d => d.CommunityId, _community.Id).Add(d => d.PostId, post.Id)), ".post-card"),
            "saved" => Problems(_context.Render<Saved>(), ".saved-item"),
            "admin-users" => Problems(_context.Render<Users>(), ".admin-user"),
            "reports" => Problems(_context.Render<Reports>(p => p.Add(r => r.CommunityId, _community.Id)), ".report-item"),
            _ => Problems(_context.Render<AccessDenied>(), "h1"),
        };

        problems.ShouldBeEmpty(string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Layout_parts_pass_the_accessibility_checks()
    {
        _context.Render<NavMenu>().ShouldBeAccessible();
        _context.Render<UserMenu>().ShouldBeAccessible();
        _context.Render<LanguagePicker>().ShouldBeAccessible();
    }

    [Fact]
    public void The_layout_lets_keyboard_users_skip_to_the_content()
    {
        var layout = _context.Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddMarkupContent(0, "<h1>Page</h1>"))));

        var skip = layout.Find("a.skip-link");
        skip.GetAttribute("href").ShouldBe("#main-content");
        skip.TextContent.ShouldContain("Skip to content");
        layout.Find("#main-content").LocalName.ShouldBe("main");
        layout.ShouldBeAccessible();
    }

    [Fact]
    public void Pinned_posts_and_errors_reach_screen_readers()
    {
        _api.Posts[0] = _api.Posts[0] with { IsPinned = true };
        var feed = _context.Render<Home>();
        feed.WaitForAssertion(() => feed.Find(".post-pinned"));

        var pin = feed.Find(".post-pinned");
        pin.GetAttribute("role").ShouldBe("img");
        pin.GetAttribute("aria-label").ShouldBe("Pinned");
        pin.GetAttribute("aria-hidden").ShouldBeNull();
    }

    [Fact]
    public void The_skip_link_moves_focus_to_the_page_content()
    {
        var layout = _context.Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddMarkupContent(0, "<h1>Page</h1>"))));

        layout.Find("a.skip-link").Click();

        _context.JSInterop.VerifyFocusAsyncInvoke().Arguments[0].ShouldBeOfType<ElementReference>();
    }

    [Fact]
    public void Important_and_urgent_are_said_in_words_not_only_in_colour()
    {
        var feed = _context.Render<Home>();
        feed.WaitForAssertion(() => feed.Find(".post-card"));

        feed.Find(".post-urgent .post-level").TextContent.ShouldContain("Urgent");
        feed.Find(".post-important .post-level").TextContent.ShouldContain("Important");
    }

    [Fact]
    public void The_checker_finds_the_usual_mistakes()
    {
        var bad = _context.Render<MarkupOnly>(p => p.Add(m => m.Html,
            """<h1>One</h1><h1>Two</h1><img src="a.png"><button><i class="rzi">add</i></button><a href="/x"></a>""" +
            """<input id="q"><span id="q"></span><div tabindex="2">x</div>""" +
            """<div role="combobox" tabindex="0">English</div><div contenteditable="true"></div>""" +
            """<span aria-hidden="true"><button>Hidden</button></span><button aria-labelledby="missing"><i class="rzi">x</i></button>"""));

        var problems = AccessibilityChecker.Check(bad, wholePage: true);

        problems.ShouldContain(p => p.StartsWith("img without alt", StringComparison.Ordinal));
        problems.Count(p => p.Contains("without a name", StringComparison.Ordinal)).ShouldBe(3);
        problems.Count(p => p.StartsWith("form field without a label", StringComparison.Ordinal)).ShouldBe(3);
        problems.ShouldContain(p => p.StartsWith("focusable element hidden from screen readers", StringComparison.Ordinal));
        problems.ShouldContain(p => p.StartsWith("tabindex", StringComparison.Ordinal));
        problems.ShouldContain("duplicate id \"q\"");
        problems.ShouldContain(p => p.Contains("exactly one h1", StringComparison.Ordinal));

        var good = _context.Render<MarkupOnly>(p => p.Add(m => m.Html,
            """<h1>One</h1><img src="a.png" alt=""><button aria-label="Add"><i class="rzi">add</i></button>""" +
            """<label for="q">Search</label><input id="q"><a href="/x" title="Open">  </a>""" +
            """<span id="lang">Language</span><div role="combobox" aria-labelledby="lang">English</div>""" +
            """<div contenteditable="true" role="textbox" aria-label="Text"></div><span aria-hidden="true"><input tabindex="-1" inert></span>"""));
        AccessibilityChecker.Check(good, wholePage: true).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("--cone-text-secondary", "#ffffff", 4.5)]
    [InlineData("--cone-important-text", "--cone-important-background", 4.5)]
    [InlineData("--cone-urgent-text", "--cone-urgent-background", 4.5)]
    [InlineData("--cone-focus-ring", "#ffffff", 3.0)]
    [InlineData("#ffffff", "--cone-focus-ring", 4.5)]
    [InlineData("#ffffff", "--cone-danger", 4.5)]
    [InlineData("#ffffff", "--cone-success", 4.5)]
    [InlineData("#ffffff", "--cone-info", 4.5)]
    [InlineData("#ffffff", "--cone-warning", 4.5)]
    [InlineData("--cone-danger", "#ffffff", 4.5)]
    public void Colours_cone_sets_itself_have_enough_contrast(string foreground, string background, double minimum)
    {
        var css = File.ReadAllText(AppCss());

        var ratio = Contrast(Colour(css, foreground), Colour(css, background));

        ratio.ShouldBeGreaterThanOrEqualTo(minimum, $"{foreground} on {background} is {ratio:F2}:1");
    }

    private static IReadOnlyList<string> Problems<T>(IRenderedComponent<T> rendered, string selector)
        where T : IComponent
    {
        rendered.WaitForAssertion(() => rendered.Find(selector));
        return AccessibilityChecker.Check(rendered, wholePage: true);
    }

    // src/COne.Web/wwwroot/app.css, found by walking up from the test output folder.
    private static string AppCss()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "COne.Web", "wwwroot", "app.css");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("src/COne.Web/wwwroot/app.css not found above the test folder.");
    }

    private static (double R, double G, double B) Colour(string css, string value)
    {
        if (value.StartsWith("--", StringComparison.Ordinal))
        {
            var match = Regex.Match(css, Regex.Escape(value) + @"\s*:\s*(#[0-9a-fA-F]{6})\s*;");
            match.Success.ShouldBeTrue($"{value} is not set to a #rrggbb colour in app.css");
            value = match.Groups[1].Value;
        }

        return (Convert.ToInt32(value[1..3], 16), Convert.ToInt32(value[3..5], 16), Convert.ToInt32(value[5..7], 16));
    }

    // WCAG 2.1 relative luminance and contrast ratio.
    private static double Contrast((double R, double G, double B) a, (double R, double G, double B) b)
    {
        static double Channel(double c)
        {
            c /= 255;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        static double Luminance((double R, double G, double B) c) => (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));

        var (light, dark) = (Math.Max(Luminance(a), Luminance(b)), Math.Min(Luminance(a), Luminance(b)));
        return (light + 0.05) / (dark + 0.05);
    }

    private sealed class NoAntiforgery : AntiforgeryStateProvider
    {
        public override AntiforgeryRequestToken? GetAntiforgeryToken() => null;
    }

    /// <summary>Renders raw markup, to test the checker itself.</summary>
    public sealed class MarkupOnly : ComponentBase
    {
        [Parameter]
        public string Html { get; set; } = string.Empty;

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder) =>
            builder.AddMarkupContent(0, Html);
    }
}
