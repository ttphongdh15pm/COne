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
            Attachments = [new AttachmentResponse(Guid.CreateVersion7(), "rules.pdf", "application/pdf", 2048, "https://site.test/rules.pdf?sig", FileScanStates.Clean)],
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
    public void Feed_shows_files_without_a_link_until_their_virus_scan_is_clean()
    {
        // CT-104: the Api gives no URL; the card says why.
        var post = FakeConeApiClient.SamplePost("Files", PostStatuses.Published) with
        {
            Attachments =
            [
                new AttachmentResponse(Guid.CreateVersion7(), "new.pdf", "application/pdf", 10, null, FileScanStates.Pending),
                new AttachmentResponse(Guid.CreateVersion7(), "bad.exe.pdf", "application/pdf", 10, null, FileScanStates.Infected),
                new AttachmentResponse(Guid.CreateVersion7(), "huge.zip", "application/zip", 10, null, FileScanStates.Failed),
            ],
        };
        _api.Posts.Add(post);

        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id));

        feed.WaitForAssertion(() => feed.FindAll(".attachment-scan").Count.ShouldBe(3));
        feed.FindAll(".post-attachments a").ShouldBeEmpty();
        var text = feed.Find(".post-attachments").TextContent;
        text.ShouldContain("Checking for viruses");
        text.ShouldContain("Blocked: a virus was found");
        text.ShouldContain("could not finish");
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

    [Fact]
    public async Task Moderators_schedule_a_draft_in_their_time_zone()
    {
        _api.Me = new COne.Contracts.Users.MeResponse(Guid.CreateVersion7(), "me@tma.com.vn", "Me", "en", "Asia/Ho_Chi_Minh");
        var page = RenderComposer();
        await TypeAsync(page, "Planned", "<p>later</p>");
        var picker = page.FindComponents<Radzen.Blazor.RadzenDatePicker<DateTime?>>()[0];

        await page.InvokeAsync(() => picker.Instance.ValueChanged.InvokeAsync(new DateTime(2026, 12, 1, 9, 0, 0)));
        page.Find("#schedule").Click();

        page.WaitForAssertion(() => page.Find("#scheduled-info"));
        _api.ScheduledAt.ShouldBe(new DateTimeOffset(2026, 12, 1, 2, 0, 0, TimeSpan.Zero));
        page.Find("#composer-message").TextContent.ShouldContain("goes out by itself");
        page.Find("#publish").TextContent.ShouldContain("Publish now");

        page.Find("#unschedule").Click();
        page.WaitForAssertion(() => page.FindAll("#scheduled-info").ShouldBeEmpty());
    }

    [Fact]
    public void Members_do_not_see_scheduling()
    {
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, FakeConeApiClient.Sample("Team", MembershipRoles.Member));
        _api.Channels.Add(new ChannelResponse(Guid.CreateVersion7(), "Open", false, true, 1, false));

        var page = RenderComposer();

        page.FindAll("#schedule").ShouldBeEmpty();
        page.Find("#expires-at");
    }

    [Fact]
    public async Task A_past_schedule_time_is_explained()
    {
        _api.ScheduleStatus = HttpStatusCode.BadRequest;
        var page = RenderComposer();
        await TypeAsync(page, "Planned", string.Empty);
        var picker = page.FindComponents<Radzen.Blazor.RadzenDatePicker<DateTime?>>()[0];
        await page.InvokeAsync(() => picker.Instance.ValueChanged.InvokeAsync(new DateTime(2020, 1, 1, 9, 0, 0)));

        page.Find("#schedule").Click();

        page.WaitForAssertion(() => page.Find("#composer-message").TextContent.ShouldContain("in the future"));
    }

    [Fact]
    public async Task An_end_date_is_set_and_removed()
    {
        var page = RenderComposer();
        await TypeAsync(page, "Seasonal", string.Empty);
        var picker = page.FindComponents<Radzen.Blazor.RadzenDatePicker<DateTime?>>()[^1];
        await page.InvokeAsync(() => picker.Instance.ValueChanged.InvokeAsync(new DateTime(2026, 12, 31, 18, 0, 0)));

        page.Find("#set-expiry").Click();
        page.WaitForAssertion(() => page.Find("#clear-expiry"));
        page.Find("#clear-expiry").Click();

        page.WaitForAssertion(() => _api.ExpirySet.Count.ShouldBe(2));
        _api.ExpirySet[0].ShouldNotBeNull();
        _api.ExpirySet[1].ShouldBeNull();
    }

    [Fact]
    public void Pinned_posts_are_marked_and_moderators_pin_from_the_feed()
    {
        var pinned = FakeConeApiClient.SamplePost("Rules", PostStatuses.Published) with { IsPinned = true, CommunityId = _community.Id };
        var other = FakeConeApiClient.SamplePost("News", PostStatuses.Published) with { CommunityId = _community.Id };
        _api.Posts.AddRange([pinned, other]);

        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id).Add(f => f.CanPin, true));
        feed.WaitForAssertion(() => feed.FindAll(".post-pinned").Count.ShouldBe(1));

        feed.FindAll(".post-pin")[1].Click();

        feed.WaitForAssertion(() => _api.Calls.ShouldContain($"pin:{other.Id}"));
        feed.WaitForAssertion(() => feed.FindAll(".post-pinned").Count.ShouldBe(2));
    }

    [Fact]
    public void The_pin_limit_is_explained()
    {
        _api.PinStatus = HttpStatusCode.Conflict;
        _api.Posts.Add(FakeConeApiClient.SamplePost("Fourth", PostStatuses.Published) with { CommunityId = _community.Id });

        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id).Add(f => f.CanPin, true));
        feed.WaitForAssertion(() => feed.Find(".post-pin"));
        feed.Find(".post-pin").Click();

        feed.WaitForAssertion(() => feed.Find("#feed-message").TextContent.ShouldContain("at most 3 pinned"));
    }

    [Fact]
    public void Readers_do_not_see_the_pin_button()
    {
        _api.Posts.Add(FakeConeApiClient.SamplePost("News", PostStatuses.Published) with { CommunityId = _community.Id });

        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id));
        feed.WaitForAssertion(() => feed.Find(".post-title"));

        feed.FindAll(".post-pin").ShouldBeEmpty();
    }

    [Fact]
    public void The_archive_shows_expired_posts()
    {
        _api.ArchivedPosts.Add(FakeConeApiClient.SamplePost("Old news", PostStatuses.Published) with { ExpiresAt = DateTimeOffset.UnixEpoch });

        var archive = _context.Render<PostArchive>(p => p.Add(a => a.CommunityId, _community.Id));

        archive.WaitForAssertion(() => archive.Find(".post-title").TextContent.ShouldBe("Old news"));
        archive.Find(".post-expires");
    }

    [Fact]
    public void Authors_see_their_drafts_and_scheduled_posts_on_the_community_page()
    {
        _api.Posts.Add(FakeConeApiClient.SamplePost("Half done", PostStatuses.Draft) with { CommunityId = _community.Id });
        _api.Posts.Add(FakeConeApiClient.SamplePost("Planned", PostStatuses.Scheduled) with { CommunityId = _community.Id, ScheduledFor = DateTimeOffset.UnixEpoch });

        var page = _context.Render<CommunityDetail>(p => p.Add(c => c.CommunityId, _community.Id));

        page.WaitForAssertion(() => page.FindAll(".my-draft").Count.ShouldBe(2));
        page.Find("#my-drafts").TextContent.ShouldContain("Scheduled for");
        page.Find("#post-archive");
    }

    [Fact]
    public void Readers_confirm_from_the_feed_and_cannot_press_twice()
    {
        var post = FakeConeApiClient.SamplePost("Safety", PostStatuses.Published) with { CommunityId = _community.Id, RequiresReadConfirmation = true };
        _api.Posts.Add(post);

        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id).Add(f => f.CurrentUserId, Guid.CreateVersion7()));
        feed.WaitForAssertion(() => feed.Find(".post-confirm"));
        feed.Find(".post-confirm").Click();

        feed.WaitForAssertion(() => feed.Find(".post-confirmed"));
        feed.FindAll(".post-confirm").ShouldBeEmpty();
        _api.Calls.ShouldContain($"confirm:{post.Id}");
    }

    [Fact]
    public void Authors_are_not_asked_to_confirm_their_own_post_and_see_statistics()
    {
        var post = FakeConeApiClient.SamplePost("Mine", PostStatuses.Published) with
        {
            CommunityId = _community.Id,
            RequiresReadConfirmation = true,
            CanViewReadStats = true,
        };
        _api.Posts.Add(post);

        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id).Add(f => f.CurrentUserId, post.AuthorId));
        feed.WaitForAssertion(() => feed.Find(".post-stats"));

        feed.FindAll(".post-confirm").ShouldBeEmpty();
        feed.Find(".post-stats").GetAttribute("href").ShouldEndWith($"/posts/{post.Id}/reads");
    }

    [Fact]
    public async Task The_composer_sends_the_confirmation_option()
    {
        var page = RenderComposer();
        await TypeAsync(page, "Confirm me", string.Empty);
        var checkbox = page.FindComponent<Radzen.Blazor.RadzenCheckBox<bool>>();

        await page.InvokeAsync(() => checkbox.Instance.ValueChanged.InvokeAsync(true));
        page.Find("#save").Click();

        page.WaitForAssertion(() => _api.CreatedPosts.ShouldHaveSingleItem().RequiresReadConfirmation.ShouldBeTrue());
    }

    private IRenderedComponent<PostReads> RenderReads(Guid postId)
    {
        var page = _context.Render<PostReads>(p => p.Add(r => r.CommunityId, _community.Id).Add(r => r.PostId, postId));
        page.WaitForAssertion(() => page.FindAll("#stat-audience, #reads-unavailable").Count.ShouldBe(1));
        return page;
    }

    [Fact]
    public void Statistics_show_counts_and_who_has_not_confirmed()
    {
        var postId = Guid.CreateVersion7();
        _api.ReadStats = new ReadStatsResponse(postId, true, 3, 2, 1,
            [new ReaderResponse(Guid.CreateVersion7(), "Binh", "binh@tma.com.vn", DateTimeOffset.UnixEpoch, null),
             new ReaderResponse(Guid.CreateVersion7(), "Chi", "chi@tma.com.vn", null, null)], null, null);

        var page = RenderReads(postId);

        page.Find("#stat-audience").TextContent.ShouldContain("3");
        page.Find("#stat-viewed").TextContent.ShouldContain("2");
        page.Find("#stat-confirmed").TextContent.ShouldContain("1");
        page.FindAll(".pending-reader").Count.ShouldBe(2);
        page.Find("#not-confirmed").TextContent.ShouldContain("Not seen");
    }

    [Fact]
    public void Reminding_is_offered_once_a_day()
    {
        var postId = Guid.CreateVersion7();
        _api.ReadStats = new ReadStatsResponse(postId, true, 2, 0, 0,
            [new ReaderResponse(Guid.CreateVersion7(), "Binh", "binh@tma.com.vn", null, null)], null, null);
        var page = RenderReads(postId);

        page.Find("#remind").Click();

        page.WaitForAssertion(() => page.Find("#reads-message").TextContent.ShouldContain("Reminder sent to 2"));
        page.Find("#remind").HasAttribute("disabled").ShouldBeTrue();
        page.Find("#next-reminder");
    }

    [Fact]
    public void The_list_downloads_as_csv()
    {
        var postId = Guid.CreateVersion7();
        _api.ReadStats = new ReadStatsResponse(postId, true, 0, 0, 0, [], null, null);
        var download = _context.JSInterop.SetupModule("./js/cone-download.js");
        download.SetupVoid("saveFile", _ => true);
        var page = RenderReads(postId);

        page.Find("#export-csv").Click();

        page.WaitForAssertion(() => download.Invocations["saveFile"].ShouldHaveSingleItem().Arguments[0].ShouldBe($"reads-{postId:N}.csv"));
    }

    [Fact]
    public void Readers_without_rights_see_an_explanation()
    {
        var page = RenderReads(Guid.CreateVersion7());

        page.Find("#reads-unavailable");
    }

    [Theory]
    [InlineData(PostImportances.Important, "post-important", "Important")]
    [InlineData(PostImportances.Urgent, "post-urgent", "Urgent")]
    public void Important_and_urgent_posts_carry_a_border_an_icon_and_a_label(string importance, string cssClass, string label)
    {
        var post = FakeConeApiClient.SamplePost("Level", PostStatuses.Published) with { Importance = importance };

        var card = _context.Render<PostCard>(p => p.Add(c => c.Post, post));

        card.Find(".post-card").ClassList.ShouldContain(cssClass);
        var badge = card.Find(".post-level");
        badge.TextContent.ShouldContain(label);
        badge.QuerySelector(".rzi").ShouldNotBeNull();
    }

    [Fact]
    public void Normal_posts_have_no_level_label()
    {
        var card = _context.Render<PostCard>(p => p.Add(c => c.Post, FakeConeApiClient.SamplePost("Plain", PostStatuses.Published)));

        card.FindAll(".post-level").ShouldBeEmpty();
        card.Find(".post-card").ClassList.ShouldNotContain("post-urgent");
    }

    [Fact]
    public async Task Choosing_urgent_forces_read_confirmation_in_the_composer()
    {
        var page = RenderComposer();
        await TypeAsync(page, "Fire drill", string.Empty);
        var level = page.FindComponent<Radzen.Blazor.RadzenDropDown<string>>();

        await page.InvokeAsync(() => level.Instance.ValueChanged.InvokeAsync(PostImportances.Urgent));
        page.Find("#urgent-note");
        page.Find("#save").Click();

        page.WaitForAssertion(() =>
        {
            var sent = _api.CreatedPosts.ShouldHaveSingleItem();
            sent.Importance.ShouldBe(PostImportances.Urgent);
            sent.RequiresReadConfirmation.ShouldBeTrue();
        });
        page.FindComponent<Radzen.Blazor.RadzenCheckBox<bool>>().Instance.Disabled.ShouldBeTrue();
    }

    [Fact]
    public void Members_are_not_offered_urgent()
    {
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, _community with { MyRole = MembershipRoles.Member });
        _api.Channels.Clear();
        _api.Channels.Add(_general with { MembersCanPost = true });

        var page = RenderComposer();
        var data = page.FindComponent<Radzen.Blazor.RadzenDropDown<string>>().Instance.Data.ShouldNotBeNull();
        var choices = data.Cast<object>().Select(c => c.ToString()).ToList();

        choices.Count.ShouldBe(2);
        choices.ShouldAllBe(c => c != null && !c.Contains(PostImportances.Urgent, StringComparison.Ordinal));
    }

    [Fact]
    public void Feed_cards_link_to_the_full_post()
    {
        var post = FakeConeApiClient.SamplePost("Long read", PostStatuses.Published) with { CommunityId = _community.Id };
        _api.Posts.Add(post);

        var feed = _context.Render<PostFeed>(p => p.Add(f => f.CommunityId, _community.Id));
        feed.WaitForAssertion(() => feed.Find(".post-open"));

        feed.Find(".post-open").GetAttribute("href").ShouldEndWith($"communities/{_community.Id}/posts/{post.Id}");
        feed.Find(".post-body").ClassList.ShouldContain("post-body-compact");
        _api.ViewedPosts.ShouldBeEmpty();
    }

    [Fact]
    public void Opening_a_post_shows_it_in_full_and_counts_as_read()
    {
        var post = FakeConeApiClient.SamplePost("Long read", PostStatuses.Published) with { CommunityId = _community.Id };
        _api.Posts.Add(post);

        var page = _context.Render<PostDetail>(p => p.Add(d => d.CommunityId, _community.Id).Add(d => d.PostId, post.Id));

        page.WaitForAssertion(() => page.Find(".post-card"));
        page.FindAll(".post-body-compact").ShouldBeEmpty();
        page.FindAll(".post-open").ShouldBeEmpty();
        _api.ViewedPosts.ShouldBe([post.Id]);
    }

    [Fact]
    public void Opening_a_missing_post_explains_it()
    {
        var page = _context.Render<PostDetail>(p => p.Add(d => d.CommunityId, _community.Id).Add(d => d.PostId, Guid.CreateVersion7()));

        page.WaitForAssertion(() => page.Find("#post-not-found"));
        _api.ViewedPosts.ShouldBeEmpty();
    }

    [Fact]
    public void The_important_filter_shows_only_important_posts_and_the_unread_badge()
    {
        _api.Posts.Add(FakeConeApiClient.SamplePost("Plain", PostStatuses.Published) with { CommunityId = _community.Id });
        _api.Posts.Add(FakeConeApiClient.SamplePost("Big news", PostStatuses.Published) with { CommunityId = _community.Id, Importance = PostImportances.Urgent });
        _api.UnreadImportant = 3;

        var page = _context.Render<CommunityDetail>(p => p.Add(d => d.CommunityId, _community.Id));
        page.WaitForAssertion(() => page.FindAll(".post-card").Count.ShouldBe(2));
        page.Find("#unread-important").TextContent.ShouldContain("3");

        page.Find("#filter-important").Click();

        page.WaitForAssertion(() => page.FindAll(".post-card").ShouldHaveSingleItem().TextContent.ShouldContain("Big news"));
        page.Find("#filter-important").GetAttribute("aria-pressed").ShouldBe("true");
    }

    [Fact]
    public void No_badge_when_everything_important_was_read()
    {
        var page = _context.Render<CommunityDetail>(p => p.Add(d => d.CommunityId, _community.Id));
        page.WaitForAssertion(() => page.Find("#filter-important"));

        page.FindAll("#unread-important").ShouldBeEmpty();
    }
}
