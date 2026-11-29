using COne.Application.Content;
using COne.Infrastructure.Content;

namespace COne.Infrastructure.Tests.Content;

/// <summary>Whitelist rules of ADR-0006 / TS-8. No Docker needed.</summary>
public sealed class HtmlRichTextTests
{
    private readonly HtmlRichText _richText = new();

    private string Full(string html) => _richText.Sanitize(html, RichTextProfile.Full);

    [Theory]
    [InlineData("<p>Hi<script>alert(1)</script></p>", "<p>Hi</p>")]
    [InlineData("<img src=x onerror=alert(1)>", "")]
    [InlineData("<p onclick=\"alert(1)\">Hi</p>", "<p>Hi</p>")]
    [InlineData("<iframe src=\"https://evil.test\"></iframe><p>Hi</p>", "<p>Hi</p>")]
    [InlineData("<svg><script>alert(1)</script></svg><p>Hi</p>", "<p>Hi</p>")]
    [InlineData("<p style=\"background-image:url(javascript:alert(1))\">Hi</p>", "<p>Hi</p>")]
    public void Sanitize_removes_script_and_event_handlers(string html, string expected)
    {
        Full(html).ShouldBe(expected);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("JaVaScRiPt:alert(1)")]
    [InlineData("data:text/html;base64,PHNjcmlwdD4=")]
    [InlineData("vbscript:msgbox(1)")]
    public void Sanitize_drops_dangerous_link_targets(string href)
    {
        Full($"<a href=\"{href}\">x</a>").ShouldNotContain("href");
    }

    [Fact]
    public void Sanitize_keeps_the_fr25_toolbox()
    {
        const string html =
            "<h1>T</h1><h2>S</h2><h3>s</h3><p><strong>b</strong> <em>i</em> <u>u</u> <s>s</s> " +
            "<span style=\"color: rgb(255, 0, 0)\">red</span> <span style=\"background-color: yellow\">hl</span> <code>c</code></p>" +
            "<ul><li>a</li></ul><ol><li>b</li></ol><blockquote>q</blockquote><pre>code</pre>" +
            "<table><tbody><tr><th>h</th><td colspan=\"2\">d</td></tr></tbody></table>";

        var result = Full(html);

        foreach (var part in new[]
                 {
                     "<h1>T</h1>", "<h2>S</h2>", "<h3>s</h3>", "<strong>b</strong>", "<em>i</em>", "<u>u</u>", "<s>s</s>",
                     "color: rgba(255, 0, 0, 1)", "background-color: rgba(255, 255, 0, 1)", "<code>c</code>",
                     "<ul><li>a</li></ul>", "<ol><li>b</li></ol>", "<blockquote>q</blockquote>", "<pre>code</pre>",
                     "<th>h</th>", "colspan=\"2\"",
                 })
        {
            result.ShouldContain(part);
        }
    }

    [Fact]
    public void Links_open_in_a_new_tab_without_passing_the_page_on()
    {
        var result = Full("<a href=\"https://tma.com.vn\" target=\"_self\" rel=\"opener\">TMA</a>");

        result.ShouldContain("href=\"https://tma.com.vn\"");
        result.ShouldContain("target=\"_blank\"");
        result.ShouldContain($"rel=\"{HtmlRichText.LinkRel}\"");
        result.ShouldNotContain("opener\"");
    }

    [Fact]
    public void Word_markup_is_reduced_to_basic_formatting()
    {
        const string word =
            "<!--[if gte mso 9]><xml><o:OfficeDocumentSettings></o:OfficeDocumentSettings></xml><![endif]-->" +
            "<style>p.MsoNormal{margin:0}</style>" +
            "<p class=\"MsoNormal\" style=\"margin:0cm;font-family:Calibri;mso-fareast-language:EN-US\">" +
            "<b><span style=\"font-size:14pt;color:#C00000\">Lịch nghỉ Tết</span></b><o:p></o:p></p>" +
            "<font face=\"Arial\">plain</font>";

        var result = Full(word);

        result.ShouldContain("Lịch nghỉ Tết");
        result.ShouldContain("<b>");
        result.ShouldContain("color: rgba(192, 0, 0, 1)");
        result.ShouldContain("plain");
        foreach (var junk in new[] { "class", "mso-", "font-size", "font-family", "margin", "<o:p", "<font", "<style", "OfficeDocumentSettings", "<xml" })
        {
            result.ShouldNotContain(junk);
        }
    }

    [Fact]
    public void Comment_profile_keeps_only_bold_italic_links_and_inline_code()
    {
        var result = _richText.Sanitize(
            "<h1>Big</h1><p><strong>b</strong> <em>i</em> <u>u</u> <span style=\"color:red\">r</span> <code>c</code> <a href=\"https://x.test\">l</a></p><table><tr><td>t</td></tr></table>",
            RichTextProfile.Comment);

        result.ShouldContain("<strong>b</strong>");
        result.ShouldContain("<em>i</em>");
        result.ShouldContain("<code>c</code>");
        result.ShouldContain("href=\"https://x.test\"");
        foreach (var removed in new[] { "<h1", "<u>", "style", "<table", "<td" })
        {
            result.ShouldNotContain(removed);
        }

        result.ShouldContain("Big");
        result.ShouldContain("t");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<p><br></p>")]
    [InlineData("<p>&nbsp;</p>")]
    public void Empty_content_becomes_an_empty_string(string? html)
    {
        Full(html ?? string.Empty).ShouldBeEmpty();
        _richText.Sanitize(html, RichTextProfile.Full).ShouldBeEmpty();
    }

    [Fact]
    public void ToPlainText_keeps_line_breaks_between_blocks()
    {
        var text = _richText.ToPlainText("<h1>Họp</h1><p>Thứ <strong>Hai</strong>&nbsp;9:00</p><ul><li>Phòng A</li><li>Phòng B</li></ul>");

        text.ShouldBe("Họp\nThứ Hai 9:00\nPhòng A\nPhòng B");
    }

    [Fact]
    public void Emoji_survive_unchanged()
    {
        Full("<p>Chúc mừng 🎉👍🏽</p>").ShouldBe("<p>Chúc mừng 🎉👍🏽</p>");
    }

    [Theory]
    [InlineData("😀")]
    [InlineData("👋🏽")]
    [InlineData("👩‍💻")]
    [InlineData("🇻🇳")]
    [InlineData("❤️")]
    public void Sanitize_keeps_emoji_as_unicode_text(string emoji)
    {
        Full($"<p>Hi {emoji}</p>").ShouldBe($"<p>Hi {emoji}</p>");
        _richText.Sanitize($"<p>{emoji}</p>", RichTextProfile.Comment).ShouldBe($"<p>{emoji}</p>");
    }

    private string Comment(string html) => _richText.Sanitize(html, RichTextProfile.Comment);

    [Theory]
    [InlineData("<p>See https://intranet.test/a?b=1 now</p>", "<p>See <a href=\"https://intranet.test/a?b=1\" rel=\"noopener noreferrer nofollow\" target=\"_blank\">https://intranet.test/a?b=1</a> now</p>")]
    [InlineData("<p>Go to www.example.com.</p>", "<p>Go to <a href=\"https://www.example.com\" rel=\"noopener noreferrer nofollow\" target=\"_blank\">www.example.com</a>.</p>")]
    [InlineData("<p>(https://x.test/wiki/A_(b))</p>", "<p>(<a href=\"https://x.test/wiki/A_(b)\" rel=\"noopener noreferrer nofollow\" target=\"_blank\">https://x.test/wiki/A_(b)</a>)</p>")]
    public void Comment_turns_typed_addresses_into_links(string html, string expected)
    {
        Comment(html).ShouldBe(expected);
    }

    [Fact]
    public void Comment_leaves_code_existing_links_and_other_schemes_alone()
    {
        Comment("<p><code>https://a.test</code></p>").ShouldBe("<p><code>https://a.test</code></p>");
        Comment("<p><a href=\"https://a.test\">https://a.test</a></p>").Split("<a ").Length.ShouldBe(2);
        Comment("<p>javascript:alert(1) ftp://files.test</p>").ShouldNotContain("<a");
        Comment("<p>a https://one.test b https://two.test</p>").Split("<a ").Length.ShouldBe(3);
    }

    [Fact]
    public void Announcements_keep_addresses_as_typed()
    {
        Full("<p>https://a.test</p>").ShouldBe("<p>https://a.test</p>");
    }

    [Fact]
    public void Comment_keeps_mentions_and_drops_other_spans_and_classes()
    {
        var id = Guid.CreateVersion7();

        var result = Comment($"<p><span class=\"mention x\" data-user-id=\"{id}\" style=\"color:red\">@A</span> "
                             + "<span class=\"evil\">plain</span> <span class=\"mention\" data-user-id=\"not-a-guid\">@B</span> <b class=\"mention\">b</b></p>");

        result.ShouldBe($"<p><span class=\"mention\" data-user-id=\"{id}\">@A</span> plain @B <b>b</b></p>");
    }

    [Fact]
    public void Mentions_are_found_and_rewritten_with_current_names()
    {
        var known = Guid.CreateVersion7();
        var unknown = Guid.CreateVersion7();
        var html = Comment($"<p><span class=\"mention\" data-user-id=\"{known}\">@Fake</span> <span class=\"mention\" data-user-id=\"{unknown}\">@Who</span> "
                           + $"<span class=\"mention\" data-user-id=\"{known}\">@again</span></p>");

        _richText.FindMentions(html).ShouldBe([known, unknown]);
        var applied = _richText.ApplyMentions(html, new Dictionary<Guid, string> { [known] = "Lan <Pham>" });

        applied.ShouldBe($"<p><span class=\"mention\" data-user-id=\"{known}\">@Lan &lt;Pham&gt;</span> @Who <span class=\"mention\" data-user-id=\"{known}\">@Lan &lt;Pham&gt;</span></p>");
        _richText.FindMentions("<p>none</p>").ShouldBeEmpty();
    }
}
