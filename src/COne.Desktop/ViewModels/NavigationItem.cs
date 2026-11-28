using CommunityToolkit.Mvvm.ComponentModel;

namespace COne.Desktop.ViewModels;

/// <summary>A section in the left navigation. <see cref="Title"/> follows the current language.</summary>
public sealed partial class NavigationItem(string key) : ObservableObject
{
    [ObservableProperty]
    private string _title = string.Empty;

    /// <summary>Resource key, also a stable identifier for the section.</summary>
    public string Key { get; } = key;
}
