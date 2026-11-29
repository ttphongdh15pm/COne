using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using COne.Application.Content;
using Ganss.Xss;

namespace COne.Infrastructure.Content;

/// <summary>Whitelist sanitizer for rich text (ADR-0006, TS-8), built on HtmlSanitizer.</summary>
public sealed partial class HtmlRichText : IRichText
{
    public const string LinkRel = "noopener noreferrer nofollow";

    private static readonly string[] FullTags =
    [
        "p", "br", "div", "span", "strong", "b", "em", "i", "u", "s", "strike", "del", "mark", "sub", "sup",
        "h1", "h2", "h3", "ul", "ol", "li", "blockquote", "pre", "code", "hr", "a",
        "table", "thead", "tbody", "tfoot", "tr", "th", "td", "caption", "colgroup", "col",
    ];

    private static readonly string[] CommentTags = ["p", "br", "strong", "b", "em", "i", "code", "a"];

    private readonly HtmlSanitizer _full = Create(FullTags, ["href", "colspan", "rowspan", "style"], ["color", "background-color", "text-align"]);
    private readonly HtmlSanitizer _comment = Create(CommentTags, ["href"], [], linkify: true);

    public string Sanitize(string? html, RichTextProfile profile)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        // Word puts conditional comments and Office namespaces around its content, and scripts or styles would otherwise
        // leave their text behind (child nodes of removed tags are kept). The sanitizer below is the security boundary.
        var cleaned = DroppedMarkup().Replace(html, string.Empty);
        var sanitizer = profile == RichTextProfile.Comment ? _comment : _full;
        var result = sanitizer.Sanitize(cleaned).Trim();
        return EmptyMarkup().IsMatch(result) ? string.Empty : result;
    }

    public string ToPlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var withBreaks = BlockEnd().Replace(html, "\n");
        var text = WebUtility.HtmlDecode(AnyTag().Replace(withBreaks, string.Empty));
        return BlankLines().Replace(text.Replace('\u00a0', ' '), "\n").Trim();
    }

    private static HtmlSanitizer Create(string[] tags, string[] attributes, string[] styles, bool linkify = false)
    {
        var sanitizer = new HtmlSanitizer(new HtmlSanitizerOptions
        {
            AllowedTags = new HashSet<string>(tags, StringComparer.OrdinalIgnoreCase),
            AllowedAttributes = new HashSet<string>(attributes, StringComparer.OrdinalIgnoreCase),
            AllowedCssProperties = new HashSet<string>(styles, StringComparer.OrdinalIgnoreCase),
            AllowedSchemes = new HashSet<string>(["http", "https", "mailto"], StringComparer.OrdinalIgnoreCase),
            UriAttributes = new HashSet<string>(["href"], StringComparer.OrdinalIgnoreCase),
        });
        sanitizer.KeepChildNodes = true;

        // Links open in a new tab and never pass the page or ranking on.
        sanitizer.PostProcessNode += (_, args) =>
        {
            if (args.Node is IElement { LocalName: "a" } link)
            {
                link.SetAttribute("rel", LinkRel);
                link.SetAttribute("target", "_blank");
            }
        };

        if (linkify)
        {
            sanitizer.PostProcessDom += (_, args) => Linkify(args.Document);
        }

        return sanitizer;
    }

    /// <summary>
    /// CT-042: web addresses typed as text in a comment become links. Text already inside a link or in code stays as it is.
    /// Runs after cleaning, so only http(s) links are created.
    /// </summary>
    private static void Linkify(IDocument document)
    {
        var texts = new List<IText>();
        Collect(document.Body, texts);
        foreach (var text in texts)
        {
            var value = text.Data;
            var matches = BareUrl().Matches(value);
            if (matches.Count == 0)
            {
                continue;
            }

            var parent = text.Parent;
            if (parent is null)
            {
                continue;
            }

            var position = 0;
            foreach (Match match in matches)
            {
                var url = TrimTrailing(match.Value);
                if (match.Index > position)
                {
                    parent.InsertBefore(document.CreateTextNode(value[position..match.Index]), text);
                }

                var href = url.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + url : url;
                var link = document.CreateElement("a");
                link.SetAttribute("href", href);
                link.SetAttribute("rel", LinkRel);
                link.SetAttribute("target", "_blank");
                link.TextContent = url;
                parent.InsertBefore(link, text);
                position = match.Index + url.Length;
            }

            if (position < value.Length)
            {
                parent.InsertBefore(document.CreateTextNode(value[position..]), text);
            }

            text.Remove();
        }
    }

    private static void Collect(INode? node, List<IText> texts)
    {
        if (node is null || node is IElement { LocalName: "a" or "code" or "pre" })
        {
            return;
        }

        if (node is IText text)
        {
            texts.Add(text);
            return;
        }

        foreach (var child in node.ChildNodes)
        {
            Collect(child, texts);
        }
    }

    // "See https://x.test/a)." -> the link is https://x.test/a; a closing bracket stays when the link has an opening one.
    private static string TrimTrailing(string url)
    {
        var end = url.Length;
        while (end > 0)
        {
            var last = url[end - 1];
            if (last is '.' or ',' or ';' or ':' or '!' or '?' or '\'' or '"')
            {
                end--;
            }
            else if (last == ')' && url[..end].Count(c => c == '(') < url[..end].Count(c => c == ')'))
            {
                end--;
            }
            else
            {
                break;
            }
        }

        return url[..end];
    }

    [GeneratedRegex(@"\b(?:https?://|www\.)[^\s<>""]+", RegexOptions.IgnoreCase)]
    private static partial Regex BareUrl();

    [GeneratedRegex("<!--[\\s\\S]*?-->|</?[ow]:[^>]*>|<(script|style|iframe|object|embed|noscript|template|svg|math|xml)\\b[\\s\\S]*?</\\1\\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex DroppedMarkup();

    [GeneratedRegex("^(<p>(\\s|&nbsp;|<br>)*</p>|\\s)*$", RegexOptions.IgnoreCase)]
    private static partial Regex EmptyMarkup();

    [GeneratedRegex("<br\\s*/?>|</(p|div|h[1-6]|li|tr|blockquote|pre|table)>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEnd();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex AnyTag();

    [GeneratedRegex("\\n\\s*\\n+")]
    private static partial Regex BlankLines();
}
