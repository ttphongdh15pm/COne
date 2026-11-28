using System.Globalization;
using COne.Localization;

namespace COne.Web.Localization;

/// <summary>
/// Razor: <c>@inject Translator T</c> then <c>@T["Nav_Feed"]</c>.
/// Uses the request culture chosen by <see cref="CultureSelection"/>; changing language reloads the page.
/// </summary>
public sealed class Translator
{
    public string this[string key] => Translations.Get(key, CultureInfo.CurrentUICulture);

    public CultureInfo Culture => CultureInfo.CurrentUICulture;

    /// <summary>A translation with placeholders, e.g. "Hello, {0}.".</summary>
    public string Format(string key, params object[] args) => string.Format(Culture, this[key], args);
}
