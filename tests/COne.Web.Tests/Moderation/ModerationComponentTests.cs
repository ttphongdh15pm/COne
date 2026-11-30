using System.Net;
using Bunit;
using COne.Contracts.Moderation;
using COne.Contracts.Posts;
using COne.Web.Api;
using COne.Web.Components.Moderation;
using COne.Web.Components.Pages.Moderation;
using COne.Web.Components.Posts;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;

namespace COne.Web.Tests.Moderation;

public sealed class ModerationComponentTests : IDisposable
{
    private static readonly Guid CommunityId = Guid.CreateVersion7();
    private static readonly Guid PostId = Guid.CreateVersion7();

    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly TestCulture _culture = new("en");

    public ModerationComponentTests()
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

    private IRenderedComponent<ReportForm> RenderForm(Guid? commentId = null) =>
        _context.Render<ReportForm>(p => p.Add(f => f.CommunityId, CommunityId).Add(f => f.PostId, PostId).Add(f => f.CommentId, commentId));

    private static ReportQueueItemResponse Item(string targetType = ReportTargets.Post, Guid? targetId = null) =>
        new(targetType, targetId ?? PostId, PostId, "Buy cheap watches", targetType == ReportTargets.Comment ? "<p>rude</p>" : null, Guid.CreateVersion7(),
            "An Nguyen", false, 2, [new ReportReasonCount(ReportReasons.Spam, 2)], ["Selling watches"], DateTimeOffset.UnixEpoch);

    private static Task ChooseAsync(IRenderedComponent<ReportForm> form, string reason) =>
        form.InvokeAsync(() => form.FindComponent<RadzenRadioButtonList<string>>().Instance.ValueChanged.InvokeAsync(reason));

    private static Task WriteNoteAsync(IRenderedComponent<ReportForm> form, string note) =>
        form.InvokeAsync(() => form.FindComponent<RadzenTextArea>().Instance.ValueChanged.InvokeAsync(note));

    [Fact]
    public async Task ReportForm_sends_the_chosen_reason_and_note()
    {
        var form = RenderForm();

        form.Find(".report-send").HasAttribute("disabled").ShouldBeTrue();
        await ChooseAsync(form, ReportReasons.Spam);
        await WriteNoteAsync(form, "Selling watches");
        form.Find(".report-send").Click();

        form.WaitForAssertion(() => form.Find(".report-result").TextContent.ShouldContain("Thank you"));
        var report = _api.Reports.ShouldHaveSingleItem();
        report.PostId.ShouldBe(PostId);
        report.CommentId.ShouldBeNull();
        report.Request.ShouldBe(new CreateReportRequest(ReportReasons.Spam, "Selling watches"));
    }

    [Fact]
    public async Task ReportForm_needs_a_note_for_another_reason()
    {
        var form = RenderForm(Guid.CreateVersion7());

        await ChooseAsync(form, ReportReasons.Other);

        form.Find(".report-send").HasAttribute("disabled").ShouldBeTrue();
        await WriteNoteAsync(form, "Wrong channel");
        form.Find(".report-send").HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task ReportForm_says_when_it_was_already_reported()
    {
        _api.ReportStatus = HttpStatusCode.Conflict;
        var form = RenderForm();
        await ChooseAsync(form, ReportReasons.Spam);

        form.Find(".report-send").Click();

        form.WaitForAssertion(() => form.Find(".report-result").TextContent.ShouldContain("already reported"));
    }

    [Fact]
    public async Task Reports_page_lists_items_and_sends_the_decision_with_the_warning()
    {
        var commentId = Guid.CreateVersion7();
        _api.ReportQueue.Add(Item());
        _api.ReportQueue.Add(Item(ReportTargets.Comment, commentId));
        var page = _context.Render<Reports>(p => p.Add(r => r.CommunityId, CommunityId));

        page.WaitForAssertion(() => page.FindAll(".report-item").Count.ShouldBe(2));
        page.Markup.ShouldContain("Spam × 2");
        page.Markup.ShouldContain("Selling watches");
        var warning = page.FindComponents<RadzenTextArea>()[1];
        await page.InvokeAsync(() => warning.Instance.ValueChanged.InvokeAsync("Please stay polite."));
        page.Find($"#report-{commentId} .report-delete").Click();
        _api.Resolutions.ShouldBeEmpty(); // Deleting takes a second click.
        page.Find($"#report-{commentId} .report-delete-confirm").Click();

        page.WaitForAssertion(() => page.FindAll(".report-item").Count.ShouldBe(1));
        _api.Resolutions.ShouldHaveSingleItem()
            .ShouldBe(new ResolveReportRequest(ReportTargets.Comment, PostId, commentId, ModerationActions.Delete, "Please stay polite."));
        page.Find("#reports-message").TextContent.ShouldContain("Done");
    }

    [Fact]
    public void Reports_page_drops_an_item_another_moderator_already_decided()
    {
        _api.ReportQueue.Add(Item());
        _api.ResolveStatus = HttpStatusCode.NotFound;
        var page = _context.Render<Reports>(p => p.Add(r => r.CommunityId, CommunityId));
        page.WaitForAssertion(() => page.FindAll(".report-item").Count.ShouldBe(1));

        page.Find(".report-keep").Click();

        page.WaitForAssertion(() => page.Find("#reports-message").TextContent.ShouldContain("Another moderator already decided"));
        page.FindAll(".report-item").ShouldBeEmpty();
    }

    [Fact]
    public void Reports_page_cancels_a_delete()
    {
        _api.ReportQueue.Add(Item());
        var page = _context.Render<Reports>(p => p.Add(r => r.CommunityId, CommunityId));
        page.WaitForAssertion(() => page.FindAll(".report-item").Count.ShouldBe(1));

        page.Find(".report-delete").Click();
        page.Find(".report-delete-cancel").Click();

        page.Find(".report-delete").ShouldNotBeNull();
        _api.Resolutions.ShouldBeEmpty();
    }

    [Fact]
    public void Reports_page_says_when_there_is_nothing_to_review()
    {
        var page = _context.Render<Reports>(p => p.Add(r => r.CommunityId, CommunityId));

        page.WaitForAssertion(() => page.Find("#reports-empty"));
    }

    [Fact]
    public void PostCard_labels_a_hidden_post_offers_unhide_to_moderators_and_report_to_others()
    {
        var post = FakeConeApiClient.SamplePost("Watches", PostStatuses.Published) with { IsHidden = true, CanUnhide = true, CanReport = true };

        var card = _context.Render<PostCard>(p => p.Add(c => c.Post, post));

        card.Find(".post-hidden").TextContent.ShouldContain("Hidden by a moderator");
        card.Find(".post-report").Click();
        card.Find(".report-form");
        card.Find(".post-unhide").Click();
        card.WaitForAssertion(() => card.FindAll(".post-hidden").ShouldBeEmpty());
        _api.HiddenChanges.ShouldHaveSingleItem().Hidden.ShouldBeFalse();
    }
}
