using System.Globalization;
using System.Text;
using COne.Application.Posts;

namespace COne.Api.Endpoints;

/// <summary>CSV of who read a post (FR-23). Times are ISO 8601 in UTC; values are quoted when needed (RFC 4180).</summary>
public static class ReadStatsCsv
{
    public static byte[] Build(ReadStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        var builder = new StringBuilder();
        builder.Append("name,email,viewed_at_utc,confirmed_at_utc\r\n");
        foreach (var reader in stats.Readers)
        {
            builder.Append(Field(reader.User.DisplayName)).Append(',')
                .Append(Field(reader.User.Email)).Append(',')
                .Append(Field(Time(reader.ViewedAt))).Append(',')
                .Append(Field(Time(reader.ConfirmedAt))).Append("\r\n");
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(builder.ToString())];
    }

    private static string Time(DateTimeOffset? value) =>
        value?.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) ?? string.Empty;

    // Quotes fields with commas, quotes or line breaks; a leading =, +, - or @ is defused so spreadsheets do not run it.
    private static string Field(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@')
        {
            value = "'" + value;
        }

        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;
    }
}
