using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using COne.Desktop.ViewModels;
using COne.Desktop.Views;

namespace COne.Desktop.Tests;

public sealed class MainWindowTests
{
    [Fact]
    public void View_model_starts_on_feed()
    {
        var viewModel = new MainWindowViewModel();

        viewModel.SelectedSection.ShouldBe("Feed");
        viewModel.Sections.ShouldContain("Lịch");
    }

    [AvaloniaFact]
    public void Selecting_a_section_updates_the_title()
    {
        var viewModel = new MainWindowViewModel();
        var window = new MainWindow { DataContext = viewModel };
        window.Show();

        viewModel.SelectedSection = "Lịch";
        Dispatcher.UIThread.RunJobs();

        var title = window.FindControl<TextBlock>("SectionTitle");
        title.ShouldNotBeNull();
        title.Text.ShouldBe("Lịch");
    }
}
