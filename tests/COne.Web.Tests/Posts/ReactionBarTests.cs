using System.Net;
using Bunit;
using COne.Contracts.Posts;
using COne.Web.Api;
using COne.Web.Components.Posts;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Posts;

public sealed class ReactionBarTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly TestCulture _culture = new("en");
    private readonly Guid _communityId = Guid.CreateVersion7();
    private readonly Guid _postId = Guid.CreateVersion7();

    public ReactionBarTests()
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

    private IRenderedComponent<ReactionBar> Render(IReadOnlyList<ReactionResponse> reactions, bool canReact = true, Guid? commentId = null)
    {
        _api.ReactionState[commentId ?? _postId] = [.. reactions];
        return _context.Render<ReactionBar>(p => p
            .Add(r => r.CommunityId, _communityId)
            .Add(r => r.PostId, _postId)
            .Add(r => r.CommentId, commentId)
            .Add(r => r.Reactions, reactions)
            .Add(r => r.CanReact, canReact));
    }

    [Fact]
    public void Reactions_show_counts_mine_and_who_reacted()
    {
        var bar = Render([new ReactionResponse("👍", 3, true, ["Me", "Lan"]), new ReactionResponse("🎉", 1, false, ["Binh"])]);

        var chips = bar.FindAll(".reaction");
        chips.Count.ShouldBe(2);
        chips[0].ClassList.ShouldContain("reaction-mine");
        chips[0].GetAttribute("aria-pressed").ShouldBe("true");
        chips[0].TextContent.ShouldContain("3");
        chips[0].GetAttribute("title").ShouldBe("You, Lan and 1 more");
        chips[1].GetAttribute("title").ShouldBe("Binh");
    }

    [Fact]
    public void Clicking_my_reaction_removes_it()
    {
        var bar = Render([new ReactionResponse("👍", 1, true, ["Me"])]);

        bar.Find(".reaction").Click();

        bar.WaitForAssertion(() => bar.FindAll(".reaction").ShouldBeEmpty());
        _api.ToggledReactions.ShouldHaveSingleItem().ShouldBe((_postId, null, "👍"));
    }

    [Fact]
    public void The_quick_bar_offers_six_emoji()
    {
        var bar = Render([]);

        bar.Find(".reaction-add").Click();
        bar.FindAll(".reaction-quick-option").Select(b => b.TextContent).ShouldBe(ReactionBar.Quick);
        bar.FindAll(".reaction-quick-option")[0].Click();

        bar.WaitForAssertion(() => bar.Find(".reaction").TextContent.ShouldContain("👍"));
        bar.FindAll(".reaction-quick").ShouldBeEmpty();
    }

    [Fact]
    public void More_opens_the_full_picker()
    {
        var module = _context.JSInterop.SetupModule("./js/cone-emoji.js");
        module.Setup<string?>("pick", _ => true).SetResult("🦄");
        var commentId = Guid.CreateVersion7();
        var bar = Render([], commentId: commentId);

        bar.Find(".reaction-add").Click();
        bar.Find(".reaction-more").Click();

        bar.WaitForAssertion(() => _api.ToggledReactions.ShouldHaveSingleItem().ShouldBe((_postId, commentId, "🦄")));
    }

    [Fact]
    public void Right_click_or_long_press_lists_who_reacted()
    {
        var bar = Render([new ReactionResponse("❤️", 2, false, ["Lan", "Binh"])]);

        bar.Find(".reaction").ContextMenu();

        bar.Find(".reaction-people").TextContent.ShouldContain("Lan, Binh");
    }

    [Fact]
    public void Guests_see_reactions_but_cannot_react()
    {
        var bar = Render([new ReactionResponse("👍", 1, false, ["Lan"])], canReact: false);

        bar.Find(".reaction").HasAttribute("disabled").ShouldBeTrue();
        bar.FindAll(".reaction-add").ShouldBeEmpty();
    }

    [Fact]
    public void The_limit_is_explained()
    {
        _api.ReactionStatus = HttpStatusCode.Conflict;
        var bar = Render([]);

        bar.Find(".reaction-add").Click();
        bar.FindAll(".reaction-quick-option")[1].Click();

        bar.WaitForAssertion(() => bar.Find(".reaction-message").TextContent.ShouldContain("at most 20"));
    }
}
