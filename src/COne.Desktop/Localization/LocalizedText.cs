using CommunityToolkit.Mvvm.ComponentModel;

namespace COne.Desktop.Localization;

/// <summary>The translation of one key that updates itself when the language changes (see <see cref="Localizer.Text"/>).</summary>
public sealed partial class LocalizedText : ObservableObject
{
    internal LocalizedText(string key, string value)
    {
        Key = key;
        Value = value;
    }

    public string Key { get; }

    [ObservableProperty]
    private string _value = string.Empty;
}
