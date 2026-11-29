using Bunit;
using COne.Contracts.Content;
using COne.Web.Api;
using COne.Web.Components.RichText;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;

namespace COne.Web.Tests.RichText;

public sealed class RichTextEditorTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly TestCulture _culture = new("en");
    private readonly BunitJSModuleInterop _module;
    private readonly BunitJSModuleInterop _emoji;

    public RichTextEditorTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
        _context.Services.AddSingleton<IConeApiClient>(_api);
        _module = _context.JSInterop.SetupModule("./js/cone-editor.js");
        _module.SetupVoid("attach", _ => true).SetVoidResult();
        _module.SetupVoid("wrapSelection", _ => true);
        _emoji = _context.JSInterop.SetupModule("./js/cone-emoji.js");
        _emoji.SetupVoid("attach", _ => true);
        _emoji.SetupVoid("open", _ => true);
        _emoji.SetupVoid("detach", _ => true);
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    private IRenderedComponent<RichTextEditor> Render(string profile, string? value = null) =>
        _context.Render<RichTextEditor>(p => p.Add(e => e.Profile, profile).Add(e => e.Value, value));

    [Fact]
    public void Full_profile_offers_the_whole_toolbox()
    {
        var editor = Render(RichTextProfiles.Full);

        editor.FindComponents<RadzenHtmlEditorBold>().Count.ShouldBe(1);
        editor.FindComponents<RadzenHtmlEditorUnderline>().Count.ShouldBe(1);
        editor.FindComponents<RadzenHtmlEditorColor>().Count.ShouldBe(1);
        editor.FindComponents<RadzenHtmlEditorBackground>().Count.ShouldBe(1);
        editor.FindComponents<RadzenHtmlEditorFormatBlock>().Count.ShouldBe(1);
        editor.FindComponents<RadzenHtmlEditorTable>().Count.ShouldBe(1);
        editor.FindComponents<RadzenHtmlEditorLink>().Count.ShouldBe(1);
        editor.FindComponents<RadzenHtmlEditorCustomTool>().Select(t => t.Instance.CommandName)
            .ShouldBe([RichTextEditor.QuoteCommand, RichTextEditor.CodeBlockCommand, RichTextEditor.InlineCodeCommand, RichTextEditor.EmojiCommand], ignoreOrder: true);
    }

    [Fact]
    public void Comment_profile_offers_bold_italic_link_and_inline_code_only()
    {
        var editor = Render(RichTextProfiles.Comment);

        editor.FindComponents<RadzenHtmlEditorBold>().Count.ShouldBe(1);
        editor.FindComponents<RadzenHtmlEditorItalic>().Count.ShouldBe(1);
        editor.FindComponents<RadzenHtmlEditorLink>().Count.ShouldBe(1);
        editor.FindComponents<RadzenHtmlEditorUnderline>().ShouldBeEmpty();
        editor.FindComponents<RadzenHtmlEditorTable>().ShouldBeEmpty();
        editor.FindComponents<RadzenHtmlEditorFormatBlock>().ShouldBeEmpty();
        editor.FindComponents<RadzenHtmlEditorCustomTool>().Select(t => t.Instance.CommandName)
            .ShouldBe([RichTextEditor.InlineCodeCommand, RichTextEditor.EmojiCommand], ignoreOrder: true);
    }

    [Fact]
    public void Keyboard_shortcuts_are_attached_with_the_link_title()
    {
        Render(RichTextProfiles.Full);

        var call = _module.Invocations["attach"].ShouldHaveSingleItem();
        call.Arguments.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Pasted_content_is_cleaned_by_the_api()
    {
        _api.CleanedHtml = "<p><b>Hi</b></p>";
        var editor = Render(RichTextProfiles.Comment);
        var html = editor.FindComponent<RadzenHtmlEditor>();
        var paste = new HtmlEditorPasteEventArgs { Html = "<p class=\"MsoNormal\"><b>Hi</b></p>" };

        await editor.InvokeAsync(() => html.Instance.Paste.InvokeAsync(paste));

        paste.Html.ShouldBe("<p><b>Hi</b></p>");
        _api.CleanRequests.ShouldHaveSingleItem().ShouldBe(("<p class=\"MsoNormal\"><b>Hi</b></p>", RichTextProfiles.Comment));
    }

    [Fact]
    public void Inline_code_wraps_the_selection()
    {
        var editor = Render(RichTextProfiles.Full);

        editor.Find("[title='Inline code']").Click();

        editor.WaitForAssertion(() => _module.Invocations["wrapSelection"].ShouldHaveSingleItem().Arguments[1].ShouldBe("code"));
    }

    [Fact]
    public void View_renders_the_stored_html()
    {
        var view = _context.Render<RichTextView>(p => p.Add(v => v.Html, "<p><strong>Hi</strong></p>"));

        view.Find("div.cone-rich-text strong").TextContent.ShouldBe("Hi");
    }

    [Fact]
    public void Emoji_picker_is_attached_with_texts_in_the_users_language()
    {
        Render(RichTextProfiles.Comment);

        var call = _emoji.Invocations["attach"].ShouldHaveSingleItem();
        var json = System.Text.Json.JsonSerializer.Serialize(call.Arguments[1]);
        json.ShouldContain("\"language\":\"en\"");
        json.ShouldContain("Recently used");
        json.ShouldContain("Skin tone");
        json.ShouldContain("Smileys");
        json.ShouldNotContain("Emoji_Group");
    }

    [Fact]
    public void Emoji_texts_follow_the_vietnamese_culture()
    {
        using var vietnamese = new TestCulture("vi");

        Render(RichTextProfiles.Full);

        var json = System.Text.Json.JsonSerializer.Serialize(_emoji.Invocations["attach"].ShouldHaveSingleItem().Arguments[1],
            new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        json.ShouldContain("\"language\":\"vi\"");
        json.ShouldContain("Dùng gần đây");
    }

    [Fact]
    public void The_emoji_tool_opens_the_picker()
    {
        var editor = Render(RichTextProfiles.Full);

        editor.Find("[title='Emoji']").Click();

        editor.WaitForAssertion(() => _emoji.Invocations["open"].ShouldHaveSingleItem());
    }
}
