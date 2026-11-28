using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using COne.Desktop.Localization;
using COne.Desktop.ViewModels;
using COne.Desktop.Views;
using COne.Localization;

namespace COne.Desktop.Tests;

public sealed class MainWindowTests
{
    [AvaloniaFact]
    public void View_model_starts_on_feed()
    {
        Localizer.Instance.SetCulture("en");
        var viewModel = new MainWindowViewModel();

        viewModel.SelectedSection.Key.ShouldBe("Nav_Feed");
        viewModel.Sections.Select(s => s.Title).ShouldContain("Calendar");
    }

    [AvaloniaFact]
    public void Language_options_show_native_names()
    {
        var viewModel = new MainWindowViewModel();

        viewModel.Languages.Select(l => l.Code).ShouldBe(new[] { "vi", "en" });
        viewModel.Languages.Single(l => l.Code == "en").NativeName.ShouldBe("English");
    }

    [AvaloniaFact]
    public void Picking_a_language_renames_the_sections()
    {
        Localizer.Instance.SetCulture("en");
        var viewModel = new MainWindowViewModel();

        viewModel.SelectedLanguage = viewModel.Languages.Single(l => l.Code == "vi");

        viewModel.Sections.Single(s => s.Key == "Nav_Calendar").Title
            .ShouldBe(Translations.Get("Nav_Calendar", Languages.Resolve("vi")));
    }

    [AvaloniaFact]
    public void Selecting_a_section_updates_the_title()
    {
        Localizer.Instance.SetCulture("en");
        var viewModel = new MainWindowViewModel();
        var window = new MainWindow { DataContext = viewModel };
        window.Show();

        viewModel.SelectedSection = viewModel.Sections.Single(s => s.Key == "Nav_Calendar");
        Dispatcher.UIThread.RunJobs();

        var title = window.FindControl<TextBlock>("SectionTitle");
        title.ShouldNotBeNull();
        title.Text.ShouldBe("Calendar");
        window.Close();
    }

    [AvaloniaFact]
    public void Xaml_text_changes_when_the_language_changes_without_restart()
    {
        Localizer.Instance.SetCulture("en");
        var window = new MainWindow { DataContext = new MainWindowViewModel() };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var label = window.FindControl<TextBlock>("LanguageLabel");
        label.ShouldNotBeNull();
        label.Text.ShouldBe("Language");

        Localizer.Instance.SetCulture("vi");
        Dispatcher.UIThread.RunJobs();

        label.Text.ShouldBe(Translations.Get("Settings_Language", Languages.Resolve("vi")));
        window.Close();
    }
}
