using System.Net;
using Bunit;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using COne.Web.Api;
using COne.Web.Components.Communities;
using COne.Web.Components.Pages.Communities;
using COne.Web.Components.Pages.Posts;
using COne.Web.Components.Posts;
using COne.Web.Components.RichText;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using COne.Web.Tests.Support;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Posts;

public sealed class PostPagesTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly COne.Web.Tests.Support.FakeFeedEvents _feed = new();
    private readonly TestCulture _culture = new("en");
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 11, 29, 3, 0, 0, TimeSpan.Zero));
    private readonly BunitJSModuleInterop _upload;
    private readonly CommunityResponse _community;
    private readonly ChannelResponse _general = new(Guid.CreateVersion7(), ChannelNames.Default, true, false, 0, false);

    public PostPagesTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
        _context.Services.AddSingleton<IConeApiClient>(_api);
        _context.Services.AddSingleton<IFeedEvents>(_feed);
        _context.Services.AddSingleton<TimeProvider>(_time);
        var editor = _context.JSInterop.SetupModule("./js/cone-editor.js");
        editor.SetupVoid("attach", _ => true);
        _upload = _context.JSInterop.SetupModule("./js/cone-upload.js");
        _upload.SetupVoid("reset", _ => true);
        _upload.Setup<List<COne.Contracts.Files.UploadedPartRequest>>("upload", _ => true).SetResult([]);

        _community = FakeConeApiClient.Sample("Team", MembershipRoles.Moderator);
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, _community);
        _api.Channels.Add(_general);
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    private NavigationManager Navigation => _context.Services.GetRequiredService<NavigationManager>();

    private IRenderedComponent<PostComposer> RenderComposer(Guid? postId = null)
    {
        var page = _context.Render<PostComposer>(p =>
        {
            p.Add(c => c.CommunityId, _community.Id);
            if (postId is { } id)
            {
                p.Add(c => c.PostId, id);
            }
        });
        page.WaitForAssertion(() => page.Find("#post-title"));
        return page;
    }

    private static async Task TypeAsync(IRenderedComponent<PostComposer> page, string title, string html)
    {
        page.Find("#post-title").Change(title);
        var editor = page.FindComponent<RichTextEditor>();
        await page.InvokeAsync(() => editor.Instance.ValueChanged.InvokeAsync(html));
    }

    [Fact]
    public async Task Drafts_are_saved_automatically_every_ten_seconds()
    {
        PostComposer.AutoSaveInterval.ShouldBe(TimeSpan.FromSeconds(10));
        var page = RenderComposer();

        _time.FireTimers();
        _api.CreatedPosts.ShouldBeEmpty();

        await TypeAsync(page, "Holiday schedule", "<p>Office closed</p>");
        _time.FireTimers();
        page.WaitForAssertion(() => _api.CreatedPosts.ShouldHaveSingleItem().Title.ShouldBe("Holiday schedule"));
        page.WaitForAssertion(() => page.Find("#autosave-status").TextContent.ShouldContain("Saved at"));

        _time.FireTimers();
        _api.UpdatedPosts.ShouldBeEmpty();

        await TypeAsync(page, "Holiday schedule", "<p>Office closed Monday</p>");
        _time.FireTimers();
        page.WaitForAssertion(() => _api.UpdatedPosts.ShouldHaveSingleItem().BodyHtml.ShouldBe("<p>Office closed Monday</p>"));
    }

    [Fact]
    public void Auto_save_waits_for_a_title()
    {
        var page = RenderComposer();
        page.InvokeAsync(() => page.FindComponent<RichTextEditor>().Instance.ValueChanged.InvokeAsync("<p>body only</p>"));

        _time.FireTimers();

        _api.CreatedPosts.ShouldBeEmpty();
        page.FindAll("#composer-message").ShouldBeEmpty();
    }

    [Fact]
    public async Task Publishing_saves_then_publishes_and_returns_to_the_community()
    {
        var page = RenderComposer();
        await TypeAsync(page, "Town hall", "<p>Friday 3 pm</p>");

        page.Find("#publish").Click();

        page.WaitForAssertion(() => Navigation.Uri.ShouldEndWith($"/communities/{_community.Id}"));
        var created = _api.Posts.ShouldHaveSingleItem();
        _api.Calls.ShouldContain($"publish:{created.Id}");
    }

    [Fact]
    public void Publishing_without_a_title_explains_it()
    {
        var page = RenderComposer();

        page.Find("#publish").Click();

        page.WaitForAssertion(() => page.Find("#composer-message").TextContent.ShouldContain("Enter a title"));
        _api.Calls.ShouldNotContain(c => c.StartsWith("publish", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Preview_shows_the_cleaned_content()
    {
        _api.CleanedHtml = "<p><b>Clean</b></p>";
        var page = RenderComposer();
        await TypeAsync(page, "Preview me", "<p class=\"x\"><b>Clean</b></p><script>x()</script>");

        page.Find("#preview").Click();

        page.WaitForAssertion(() => page.Find("#post-preview .post-title").TextContent.ShouldBe("Preview me"));
        page.Find("#post-preview .post-body").InnerHtml.ShouldBe("<p><b>Clean</b></p>");
    }

    [Fact]
    public async Task Picking_files_saves_the_draft_and_attaches_each_file()
    {
        _upload.Setup<List<SelectedFile>>("describeAll", _ => true)
            .SetResult([new SelectedFile("Báo cáo.pdf", 1200, "application/pdf"), new SelectedFile("Ảnh.png", 300, "image/png")]);
        var page = RenderComposer();
        await TypeAsync(page, "With files", "<p>See attached</p>");

        page.Find("#attachment-file").Change(string.Empty);

        page.WaitForAssertion(() => page.FindAll(".composer-attachment").Count.ShouldBe(2));
        _api.CreatedPosts.ShouldHaveSingleItem();
        _api.StartedUploads.Select(u => u.FileName).ShouldBe(["Báo cáo.pdf", "Ảnh.png"]);
        _api.CompletedUploads.Select(u => u.FileName).ShouldBe(["Báo cáo.pdf", "Ảnh.png"]);
        page.Markup.ShouldContain("Attachments (2/10)");
    }

    [Fact]
    public void Files_need_a_title_first()
    {
        _upload.Setup<List<SelectedFile>>("describeAll", _ => true).SetResult([new SelectedFile("a.pdf", 10, "application/pdf")]);
        var page = RenderComposer();

        page.Find("#attachment-file").Change(string.Empty);

        page.WaitForAssertion(() => page.Find("#composer-message").TextContent.ShouldContain("Enter a title first"));
        _api.StartedUploads.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_eleventh_attachment_is_refused_with_an_explanation()
    {
        _api.CompleteUploadStatus = HttpStatusCode.Conflict;
        _upload.Setup<List<SelectedFile>>("describeAll", _ => true).SetResult([new SelectedFile("eleven.pdf", 10, "application/pdf")]);
        var page = RenderComposer();
        await TypeAsync(page, "Many files", string.Empty);

        page.Find("#attachment-file").Change(string.Empty);

        page.WaitForAssertion(() => page.Find("#composer-message").TextContent.ShouldContain("at most 10 attachments"));
    }

    [Fact]
    public async Task Published_posts_are_saved_on_purpose_only()
    {
        var published = FakeConeApiClient.SamplePost("Published", PostStatuses.Published) with { CommunityId = _community.Id };
        _api.Posts.Add(published);
        var page = RenderComposer(published.Id);
        page.FindAll("#publish").ShouldBeEmpty();
        await TypeAsync(page, "Published (fixed)", "<p>fixed</p>");

        _time.FireTimers();
        _api.UpdatedPosts.ShouldBeEmpty();

        page.Find("#save").Click();
        page.WaitForAssertion(() => _api.UpdatedPosts.ShouldHaveSingleItem().Title.ShouldBe("Published (fixed)"));
        page.WaitForAssertion(() => page.Find("#composer-message").TextContent.ShouldContain("edited"));
    }

    [Fact]
    public void Others_posts_cannot_be_opened_for_editing()
    {
        var other = FakeConeApiClient.SamplePost("Theirs", PostStatuses.Published, canEdit: false);
        _api.Posts.Add(other);

        var page = _context.Render<PostComposer>(p => p.Add(c => c.CommunityId, _community.Id).Add(c => c.PostId, other.Id));

        page.WaitForAssertion(() => page.Find("#composer-unavailable"));
    }

    [Fact]
    public void Members_without_an_open_channel_cannot_compose()
    {
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, FakeConeApiClient.Sample("Team", MembershipRoles.Member));

        var page = _context.Render<PostComposer>(p => p.Add(c => c.CommunityId, _community.Id));

        page.WaitForAssertion(() => page.Find("#composer-unavailable"));
    }

    [Fact]
    public void Feed_shows_published_posts_with_the_edited_label_and_attachments()
    {
        var edited = FakeConeApiClient.SamplePost("Updated rules", PostStatuses.Published) with
        {
            EditedAt = DateTimeOffset.UnixEpoch,
            Attachments = [new AttachmentResponse(Guid.CreateVersion7(), "rules.pdf", "application/pdf", 2048, "https://site.test/rules.pdf?sig")],
        };
        _api.Posts.Add(edited);
        _api.Posts.Add(FakeConeApiClient.SamplePost("Secret draft", PostStatuses.Draft));

        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id));

        feed.WaitForAssertion(() => feed.Find(".post-title").TextContent.ShouldBe("Updated rules"));
        feed.Find(".post-edited").TextContent.ShouldContain("Edited");
        feed.Find(".post-attachments a").GetAttribute("href").ShouldBe("https://site.test/rules.pdf?sig");
        feed.Find(".post-attachments").TextContent.ShouldContain("2 KB");
        feed.Markup.ShouldNotContain("Secret draft");
    }

    [Fact]
    public void Feed_loads_more_pages()
    {
        for (var i = 0; i < PostFeed.PageSize + 5; i++)
        {
            _api.Posts.Add(FakeConeApiClient.SamplePost($"Post {i}", PostStatuses.Published));
        }

        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id));
        feed.WaitForAssertion(() => feed.FindAll(".post-card").Count.ShouldBe(PostFeed.PageSize));

        feed.Find("#load-more").Click();

        feed.WaitForAssertion(() => feed.FindAll(".post-card").Count.ShouldBe(PostFeed.PageSize + 5));
        feed.FindAll("#load-more").ShouldBeEmpty();
    }

    [Fact]
    public void Moderators_see_the_new_post_button()
    {
        var page = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, _community.Id));

        page.WaitForAssertion(() => page.Find("#new-post"));
        page.Find("#post-feed");
    }

    [Fact]
    public void Members_see_the_button_only_when_a_channel_lets_them_post()
    {
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, FakeConeApiClient.Sample("Team", MembershipRoles.Member));

        var closed = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, _community.Id));
        closed.WaitForAssertion(() => closed.Find("#post-feed"));
        closed.FindAll("#new-post").ShouldBeEmpty();

        _api.Channels.Add(new ChannelResponse(Guid.CreateVersion7(), "Open", false, true, 1, false));
        var open = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, _community.Id));
        open.WaitForAssertion(() => open.Find("#new-post"));
    }

    [Fact]
    public async Task New_posts_appear_in_the_feed_without_a_reload()
    {
        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id));
        feed.WaitForAssertion(() => feed.Find("#no-posts"));
        _feed.Subscribed.ShouldBe([_community.Id]);

        var post = FakeConeApiClient.SamplePost("Breaking news", PostStatuses.Published) with { CommunityId = _community.Id };
        _api.Posts.Add(post);
        await _feed.RaiseAsync(new FeedEvent(FeedEventKinds.Published, _community.Id, post.ChannelId, post.Id));

        feed.WaitForAssertion(() => feed.Find(".post-title").TextContent.ShouldBe("Breaking news"));
    }

    [Fact]
    public async Task A_channel_feed_ignores_other_channels()
    {
        var channelId = Guid.CreateVersion7();
        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id).Add(f => f.ChannelId, channelId));
        feed.WaitForAssertion(() => feed.Find("#no-posts"));
        var calls = _api.Calls.Count;

        _api.Posts.Add(FakeConeApiClient.SamplePost("Elsewhere", PostStatuses.Published));
        await _feed.RaiseAsync(new FeedEvent(FeedEventKinds.Published, _community.Id, Guid.CreateVersion7(), Guid.CreateVersion7()));

        feed.Find("#no-posts");
        _api.Calls.Count.ShouldBe(calls);
    }

    [Fact]
    public async Task Leaving_the_page_stops_listening()
    {
        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id));
        feed.WaitForAssertion(() => _feed.Subscribed.ShouldHaveSingleItem());

        // What Blazor does when the page goes away.
        await feed.InvokeAsync(() => feed.Instance.DisposeAsync().AsTask());

        _feed.Subscribed.ShouldBeEmpty();
    }
}
