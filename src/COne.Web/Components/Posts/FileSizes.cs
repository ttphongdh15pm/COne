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
        return TimeZoneInfo.ConvertTime(value, Zone(timeZoneId)).ToString("g", culture);
    }

    /// <summary>A date and time the user picked in their own time zone, as an instant.</summary>
    public static DateTimeOffset ToUtc(DateTime local, string? timeZoneId)
    {
        var zone = Zone(timeZoneId);
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return new DateTimeOffset(unspecified, zone.GetUtcOffset(unspecified)).ToUniversalTime();
    }

    /// <summary>The instant as a date and time in the user's time zone (for date pickers).</summary>
    public static DateTime ToLocal(DateTimeOffset value, string? timeZoneId) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(value, Zone(timeZoneId)).DateTime, DateTimeKind.Unspecified);

    private static TimeZoneInfo Zone(string? timeZoneId) =>
        !string.IsNullOrWhiteSpace(timeZoneId) && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var found) ? found : TimeZoneInfo.Utc;
}
