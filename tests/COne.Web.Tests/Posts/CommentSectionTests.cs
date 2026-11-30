using System.Net;
using Bunit;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using COne.Web.Api;
using COne.Web.Components.Posts;
using COne.Web.Components.RichText;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using COne.Web.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Posts;

public sealed class CommentSectionTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly FakeFeedEvents _feed = new();
    private readonly TestCulture _culture = new("en");
    private readonly Guid _communityId = Guid.CreateVersion7();
    private readonly Guid _postId = Guid.CreateVersion7();

    public CommentSectionTests()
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

    private CommentListResponse List(params CommentResponse[] comments) =>
        new(_postId, true, true, false, comments.Sum(c => 1 + c.Replies.Count), comments);

    private IRenderedComponent<CommentSection> Render()
    {
        var section = _context.Render<CommentSection>(p => p.Add(c => c.CommunityId, _communityId).Add(c => c.PostId, _postId));
        section.WaitForAssertion(() => section.Find("#comments-title"));
        return section;
    }

    private async Task TypeAsync(IRenderedComponent<CommentSection> section, string html, int editor = 0)
    {
        var component = section.FindComponents<RichTextEditor>()[editor];
        await section.InvokeAsync(() => component.Instance.ValueChanged.InvokeAsync(html));
    }

    [Fact]
    public void Threads_show_comments_with_their_replies_and_link_previews()
    {
        var reply = FakeConeApiClient.SampleComment("Lan", "<p>Me too</p>");
        _api.CommentList = List(FakeConeApiClient.SampleComment("Binh", "<p>See <a href=\"https://wiki.test/\">wiki</a></p>") with { Replies = [reply] });
        _api.LinkTitles["https://wiki.test/"] = "Team wiki";

        var section = Render();

        section.Find("#comments-title").TextContent.ShouldContain("Comments (2)");
        section.FindAll(".comment-thread").Count.ShouldBe(1);
        section.Find(".comment-replies .comment").TextContent.ShouldContain("Me too");
        section.WaitForAssertion(() => section.Find(".link-preview-title").TextContent.ShouldBe("Team wiki"));
    }

    [Fact]
    public async Task Writing_a_comment_sends_it_with_mentions_enabled_in_the_editor()
    {
        _api.CommentList = List();
        var section = Render();
        section.FindComponent<RichTextEditor>().Instance.MentionCommunityId.ShouldBe(_communityId);

        await TypeAsync(section, "<p>Hello</p>");
        section.Find("#send-comment").Click();

        section.WaitForAssertion(() => section.Find(".comment").TextContent.ShouldContain("Hello"));
        _api.CreatedComments.ShouldHaveSingleItem().ParentId.ShouldBeNull();
    }

    [Fact]
    public async Task Replies_go_to_the_top_level_comment()
    {
        var top = FakeConeApiClient.SampleComment("Binh", "<p>Question</p>");
        _api.CommentList = List(top);
        var section = Render();

        section.Find(".comment-reply").Click();
        await TypeAsync(section, "<p>Answer</p>", editor: 1);
        section.Find(".send-reply").Click();

        section.WaitForAssertion(() => section.Find(".comment-replies .comment").TextContent.ShouldContain("Answer"));
        _api.CreatedComments.ShouldHaveSingleItem().ParentId.ShouldBe(top.Id);
    }

    [Fact]
    public void Turned_off_comments_hide_the_editor()
    {
        _api.CommentList = List() with { CommentsEnabled = false, CanComment = false };

        var section = Render();

        section.Find("#comments-off");
        section.FindAll("#new-comment").ShouldBeEmpty();
        section.FindAll("#comments-enabled").ShouldBeEmpty();
    }

    [Fact]
    public async Task The_author_can_turn_comments_off()
    {
        _api.CommentList = List() with { CanToggle = true };
        var section = Render();
        var toggle = section.FindComponent<Radzen.Blazor.RadzenSwitch>();

        await section.InvokeAsync(() => toggle.Instance.ValueChanged.InvokeAsync(false));

        section.WaitForAssertion(() => section.Find("#comments-off"));
    }

    [Fact]
    public void Deleting_asks_first()
    {
        var mine = FakeConeApiClient.SampleComment("Me", "<p>Oops</p>");
        _api.CommentList = List(mine, FakeConeApiClient.SampleComment("Binh", "<p>Theirs</p>", canEdit: false, canDelete: false));
        var section = Render();
        section.FindAll(".comment-delete").Count.ShouldBe(1);

        section.Find(".comment-delete").Click();
        _api.DeletedComments.ShouldBeEmpty();
        section.Find(".comment-delete-confirm").Click();

        section.WaitForAssertion(() => section.FindAll(".comment-thread").Count.ShouldBe(1));
        _api.DeletedComments.ShouldBe([mine.Id]);
    }

    [Fact]
    public void Deleted_comments_with_replies_show_a_placeholder()
    {
        _api.CommentList = List(FakeConeApiClient.SampleComment("Binh", string.Empty) with
        {
            IsDeleted = true,
            CanEdit = false,
            CanDelete = false,
            Replies = [FakeConeApiClient.SampleComment("Lan", "<p>Still here</p>")],
        });

        var section = Render();

        section.Find(".comment-deleted").TextContent.ShouldContain("This comment was deleted.");
        section.Find(".comment-replies").TextContent.ShouldContain("Still here");
    }

    [Fact]
    public async Task Comments_from_others_appear_without_reloading()
    {
        _api.CommentList = List();
        var section = Render();
        var calls = _api.CommentListCalls;
        _api.CommentList = List(FakeConeApiClient.SampleComment("Binh", "<p>New!</p>"));

        await _feed.RaiseAsync(new FeedEvent(FeedEventKinds.Comments, _communityId, Guid.CreateVersion7(), Guid.CreateVersion7()));
        _api.CommentListCalls.ShouldBe(calls);
        await _feed.RaiseAsync(new FeedEvent(FeedEventKinds.Comments, _communityId, Guid.CreateVersion7(), _postId));

        section.WaitForAssertion(() => section.Find(".comment").TextContent.ShouldContain("New!"));
    }

    [Fact]
    public async Task Mention_suggestions_come_from_the_community_members()
    {
        _api.Members.Add(FakeConeApiClient.SampleMember("Binh Tran", MembershipRoles.Member));
        _api.Members.Add(FakeConeApiClient.SampleMember("Lan Pham", MembershipRoles.Member));
        _api.CommentList = List();
        var section = Render();
        var editor = section.FindComponent<RichTextEditor>().Instance;

        var found = await section.InvokeAsync(() => editor.SuggestMentionsAsync("binh"));

        found.ShouldHaveSingleItem().DisplayName.ShouldBe("Binh Tran");
        _api.MemberSearch.ShouldBe("binh");
    }

    [Fact]
    public async Task Failures_are_explained()
    {
        _api.CommentList = List();
        _api.CommentStatus = HttpStatusCode.Conflict;
        var section = Render();
        await TypeAsync(section, "<p>Late</p>");

        section.Find("#send-comment").Click();

        section.WaitForAssertion(() => section.Find("#comment-message").TextContent.ShouldContain("turned off"));
    }

    [Fact]
    public void A_hidden_comment_is_labelled_and_moderators_can_show_it_again()
    {
        var hidden = FakeConeApiClient.SampleComment("Binh", "<p>Off topic</p>") with { IsHidden = true, CanUnhide = true };
        _api.CommentList = List(hidden);
        var section = Render();

        section.Find(".comment-hidden").TextContent.ShouldContain("Hidden by a moderator");
        section.Find(".comment-unhide").Click();

        section.WaitForAssertion(() => _api.HiddenChanges.ShouldHaveSingleItem().ShouldBe((_postId, (Guid?)hidden.Id, false)));
    }

    [Fact]
    public void Others_can_report_a_comment_from_its_actions()
    {
        _api.CommentList = List(FakeConeApiClient.SampleComment("Binh", "<p>Rude</p>") with { CanReport = true });
        var section = Render();
        section.FindAll(".comment-unhide").ShouldBeEmpty();

        section.Find(".comment-report").Click();

        section.WaitForAssertion(() => section.Find(".report-send"));
    }
}
