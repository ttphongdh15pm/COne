using System.Globalization;

namespace COne.Localization;

/// <summary>Languages the UI supports (NFR-07). To add one, see TS-22.</summary>
public static class Languages
{
    /// <summary>First entry is the default, used when a requested language is not supported.</summary>
    public static readonly IReadOnlyList<CultureInfo> Supported =
    [
        CultureInfo.GetCultureInfo("vi"),
        CultureInfo.GetCultureInfo("en"),
    ];

    public static CultureInfo Default => Supported[0];

    public static CultureInfo Resolve(string? languageCode) =>
        Supported.FirstOrDefault(c => string.Equals(c.Name, languageCode, StringComparison.OrdinalIgnoreCase))
        ?? Default;
}
