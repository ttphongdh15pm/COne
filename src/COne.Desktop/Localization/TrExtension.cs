using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace COne.Desktop.Localization;

/// <summary>
/// XAML: <c>Text="{l:Tr Nav_Feed}"</c> with <c>xmlns:l="using:COne.Desktop.Localization"</c>.
/// Returns a one-way binding to <see cref="Localizer"/>, so the text changes when the language changes.
/// </summary>
public sealed class TrExtension : MarkupExtension
{
    public TrExtension()
    {
    }

    public TrExtension(string key) => Key = key;

    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding(nameof(LocalizedText.Value)) { Source = Localizer.Instance.Text(Key), Mode = BindingMode.OneWay };
}
