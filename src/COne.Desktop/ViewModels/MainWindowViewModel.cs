using CommunityToolkit.Mvvm.ComponentModel;
using COne.Desktop.Localization;

namespace COne.Desktop.ViewModels;

/// <summary>Shell view model. Login and real pages come with CT-014.</summary>
public sealed partial class MainWindowViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<string> SectionKeys =
        ["Nav_Feed", "Nav_Communities", "Nav_Calendar", "Nav_Documents", "Nav_Saved", "Nav_Settings"];

    private readonly Localizer _localizer;

    public MainWindowViewModel()
        : this(Localizer.Instance)
    {
    }

    public MainWindowViewModel(Localizer localizer)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        _localizer = localizer;

        Sections = SectionKeys.Select(key => new NavigationItem(key)).ToList();
        Languages = Localizer.SupportedCultures
            .Select(c => new LanguageOption(c.Name, localizer[$"Language_{c.Name}"]))
            .ToList();

        SelectedSection = Sections[0];
        SelectedLanguage = Languages.First(l => l.Code == localizer.Culture.Name);

        RefreshTexts();

        // The localizer lives as long as the app, so this subscription never needs removing.
        _localizer.CultureChanged += (_, _) => RefreshTexts();
    }

    public IReadOnlyList<NavigationItem> Sections { get; }

    public IReadOnlyList<LanguageOption> Languages { get; }

    [ObservableProperty]
    public partial NavigationItem SelectedSection { get; set; }

    [ObservableProperty]
    public partial LanguageOption SelectedLanguage { get; set; }

    partial void OnSelectedLanguageChanged(LanguageOption value) => _localizer.SetCulture(value.Code);

    private void RefreshTexts()
    {
        foreach (var section in Sections)
        {
            section.Title = _localizer[section.Key];
        }
    }
}
