using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace COne.Desktop.Localization;

/// <summary>
/// Looks up UI strings in Resources/Strings*.resx and switches language at runtime (NFR-07, TS-22).
/// Bind with {l:Tr Key} in XAML; view models read <c>Localizer[key]</c> and listen to <see cref="CultureChanged"/>.
/// To add a language: add Resources/Strings.&lt;code&gt;.resx with every key, then add the code to <see cref="SupportedCultures"/>.
/// </summary>
public sealed class Localizer : INotifyPropertyChanged
{
    /// <summary>First entry is the fallback when the requested language is not supported.</summary>
    public static readonly IReadOnlyList<CultureInfo> SupportedCultures =
    [
        CultureInfo.GetCultureInfo("vi"),
        CultureInfo.GetCultureInfo("en"),
    ];

    private static readonly ResourceManager Strings = new("COne.Desktop.Resources.Strings", typeof(Localizer).Assembly);

    private readonly Dictionary<string, LocalizedText> _texts = new(StringComparer.Ordinal);

    private Localizer()
    {
        Culture = Resolve(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        Apply(Culture);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler? CultureChanged;

    public static Localizer Instance { get; } = new();

    public static CultureInfo DefaultCulture => SupportedCultures[0];

    public CultureInfo Culture { get; private set; }

    /// <summary>The translated text, or "[key]" when the key is missing so gaps are visible.</summary>
    public string this[string key] => Strings.GetString(key, Culture) ?? $"[{key}]";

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

    public static CultureInfo Resolve(string? languageCode) =>
        SupportedCultures.FirstOrDefault(c => string.Equals(c.Name, languageCode, StringComparison.OrdinalIgnoreCase))
        ?? DefaultCulture;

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
