using System.Net;
using System.Text.RegularExpressions;

namespace COne.Web.Components.RichText;

/// <summary>Links in HTML that the Api cleaned (CT-042).</summary>
public static partial class LinkFinder
{
    /// <summary>Distinct http(s) links in the order they appear, at most <paramref name="max"/>.</summary>
    public static IReadOnlyList<string> Find(string? html, int max) =>
        string.IsNullOrEmpty(html)
            ? []
            : [.. Href().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value))
                .Where(u => u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.Ordinal)
                .Take(max)];

    [GeneratedRegex("<a\\s[^>]*href=\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex Href();
}
