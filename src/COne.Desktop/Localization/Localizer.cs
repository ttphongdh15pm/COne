using System.ComponentModel;
using System.Globalization;
using COne.Localization;

namespace COne.Desktop.Localization;

/// <summary>
/// Desktop wrapper around the shared translations (COne.Localization) that switches language at runtime (NFR-07, TS-22).
/// Bind with {l:Tr Key} in XAML; view models read <c>Localizer[key]</c> and listen to <see cref="CultureChanged"/>.
/// </summary>
public sealed class Localizer : INotifyPropertyChanged
{
    private readonly Dictionary<string, LocalizedText> _texts = new(StringComparer.Ordinal);

    private Localizer()
    {
        Culture = Resolve(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        Apply(Culture);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler? CultureChanged;

    public static Localizer Instance { get; } = new();

    public static IReadOnlyList<CultureInfo> SupportedCultures => Languages.Supported;

    public static CultureInfo DefaultCulture => Languages.Default;

    public CultureInfo Culture { get; private set; }

    /// <summary>The translated text, or "[key]" when the key is missing so gaps are visible.</summary>
    public string this[string key] => Translations.Get(key, Culture);

    /// <summary>
    /// A live text for <paramref name="key"/>: its <see cref="LocalizedText.Value"/> changes with the language.
    /// One instance per key, so XAML bindings ({l:Tr}) stay cheap.
    /// </summary>
    public LocalizedText Text(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!_texts.TryGetValue(key, out var text))
        {
            text = new LocalizedText(key, this[key]);
            _texts.Add(key, text);
        }

        return text;
    }

    public static CultureInfo Resolve(string? languageCode) => Languages.Resolve(languageCode);

    public void SetCulture(string? languageCode)
    {
        var culture = Resolve(languageCode);
        if (culture.Equals(Culture))
        {
            return;
        }

        Culture = culture;
        Apply(culture);

        foreach (var text in _texts.Values)
        {
            text.Value = this[text.Key];
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Culture)));
        CultureChanged?.Invoke(this, EventArgs.Empty);
    }

    // Dates and numbers follow the UI language.
    private static void Apply(CultureInfo culture)
    {
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }
}
