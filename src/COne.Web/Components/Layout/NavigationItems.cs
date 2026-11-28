namespace COne.Web.Components.Layout;

/// <summary>Left menu entries. Key is the translation key; Path is the page route.</summary>
public sealed record NavigationItem(string Key, string Path, string Icon);

public static class NavigationItems
{
    public static readonly IReadOnlyList<NavigationItem> All =
    [
        new("Nav_Feed", "/", "dynamic_feed"),
        new("Nav_Communities", "/communities", "groups"),
        new("Nav_Calendar", "/calendar", "calendar_month"),
        new("Nav_Documents", "/documents", "folder"),
        new("Nav_Saved", "/saved", "bookmark"),
        new("Nav_Settings", "/settings", "settings"),
    ];

    /// <summary>The entry whose path matches <paramref name="path"/> exactly, or the feed.</summary>
    public static NavigationItem ForPath(string path) =>
        All.FirstOrDefault(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
