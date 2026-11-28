using System.Globalization;
using System.Text;

namespace COne.Domain.Communities;

/// <summary>URL-safe identifier made from a name: lower case ASCII letters, digits and dashes.</summary>
public static class Slug
{
    public const string Fallback = "community";

    public static string From(string name, int maxLength = Community.MaxSlugLength)
    {
        ArgumentNullException.ThrowIfNull(name);

        // Strip diacritics (Vietnamese: "đ" has no decomposition and is mapped by hand).
        var decomposed = name.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastWasDash = true;
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
                lastWasDash = false;
            }
            else if (!lastWasDash)
            {
                builder.Append('-');
                lastWasDash = true;
            }
        }

        var slug = builder.ToString().Trim('-');
        if (slug.Length > maxLength)
        {
            slug = slug[..maxLength].TrimEnd('-');
        }

        return slug.Length == 0 ? Fallback : slug;
    }

    /// <summary>"it-team" then "it-team-2", "it-team-3"... staying within the maximum length.</summary>
    public static string WithSuffix(string slug, int number, int maxLength = Community.MaxSlugLength)
    {
        ArgumentNullException.ThrowIfNull(slug);
        if (number <= 1)
        {
            return slug;
        }

        var suffix = "-" + number.ToString(CultureInfo.InvariantCulture);
        var head = slug.Length + suffix.Length > maxLength ? slug[..(maxLength - suffix.Length)].TrimEnd('-') : slug;
        return head + suffix;
    }
}
