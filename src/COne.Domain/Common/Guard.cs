namespace COne.Domain.Common;

internal static class Guard
{
    public static Guid NotEmpty(Guid value, string paramName) =>
        value == Guid.Empty ? throw new ArgumentException("Value must not be an empty GUID.", paramName) : value;

    public static string Text(string value, int maxLength, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        var trimmed = value.Trim();
        return trimmed.Length > maxLength
            ? throw new ArgumentException($"Value must be at most {maxLength} characters.", paramName)
            : trimmed;
    }

    public static string? OptionalText(string? value, int maxLength, string paramName) =>
        string.IsNullOrWhiteSpace(value) ? null : Text(value, maxLength, paramName);

    public static DateTimeOffset Utc(DateTimeOffset value, string paramName) =>
        value.Offset == TimeSpan.Zero ? value : throw new ArgumentException("Timestamps must be in UTC.", paramName);
}
