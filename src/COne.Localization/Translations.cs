using System.Globalization;
using System.Resources;

namespace COne.Localization;

/// <summary>Looks up UI strings in Resources/Strings*.resx.</summary>
public static class Translations
{
    private static readonly ResourceManager Strings = new("COne.Localization.Resources.Strings", typeof(Translations).Assembly);

    /// <summary>The translated text, or "[key]" when the key is missing so gaps are visible.</summary>
    public static string Get(string key, CultureInfo culture) => Strings.GetString(key, culture) ?? $"[{key}]";
}
