using COne.Domain.Common;

namespace COne.Domain.Users;

/// <summary>A person who signs in through Keycloak (FR-01, FR-04).</summary>
public sealed class User : Entity
{
    public const int MaxExternalIdLength = 128;
    public const int MaxEmailLength = 320;
    public const int MaxDisplayNameLength = 200;
    public const string DefaultLocale = "vi";
    public const string DefaultTimeZoneId = "Asia/Ho_Chi_Minh";

    private User()
    {
    }

    /// <summary>The "sub" claim from the identity provider.</summary>
    public string ExternalId { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public string Locale { get; private set; } = DefaultLocale;

    /// <summary>IANA time zone, used to show times (NFR-04).</summary>
    public string TimeZoneId { get; private set; } = DefaultTimeZoneId;

    public bool IsActive { get; private set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static User Create(string externalId, string email, string displayName, DateTimeOffset now) => new()
    {
        ExternalId = Guard.Text(externalId, MaxExternalIdLength, nameof(externalId)),
        Email = Guard.Text(email, MaxEmailLength, nameof(email)).ToLowerInvariant(),
        DisplayName = Guard.Text(displayName, MaxDisplayNameLength, nameof(displayName)),
        CreatedAt = Guard.Utc(now, nameof(now)),
        UpdatedAt = now,
    };
}
