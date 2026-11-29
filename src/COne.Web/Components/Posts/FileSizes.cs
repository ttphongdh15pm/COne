using System.Globalization;

namespace COne.Web.Components.Posts;

public static class FileSizes
{
    public static string Format(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1024d:0.#} KB"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024d * 1024):0.#} MB"),
    };
}

/// <summary>Times are stored in UTC and shown in the user's time zone (the server may run in UTC).</summary>
public static class LocalTime
{
    public static string Format(DateTimeOffset value, string? timeZoneId, CultureInfo culture)
    {
        var zone = !string.IsNullOrWhiteSpace(timeZoneId) && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var found) ? found : TimeZoneInfo.Utc;
        return TimeZoneInfo.ConvertTime(value, zone).ToString("g", culture);
    }
}
