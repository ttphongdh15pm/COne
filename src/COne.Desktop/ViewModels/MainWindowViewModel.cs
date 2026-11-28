using CommunityToolkit.Mvvm.ComponentModel;

namespace COne.Desktop.ViewModels;

/// <summary>Shell view model. Navigation and login are built in CT-014.</summary>
public sealed partial class MainWindowViewModel : ViewModelBase
{
    // TODO(CT-108): move UI strings to resources (vi, en).
    public static readonly IReadOnlyList<string> DefaultSections =
        ["Feed", "Community", "Lịch", "Tài liệu", "Đã lưu", "Cài đặt"];

    [ObservableProperty]
    private string _selectedSection = DefaultSections[0];

    public string Title => "COne";

    public IReadOnlyList<string> Sections { get; } = DefaultSections;
}
