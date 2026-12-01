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

    /// <summary>
    /// The Keycloak realm role cone-admin as of the last sign-in (CT-104). Permission checks use the token; this copy only
    /// lets background jobs find the admins, for example to alert them about an infected file.
    /// </summary>
    public bool IsSystemAdmin { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>
    /// CT-013: an admin locked the account (it is also disabled in Keycloak). A locked user may not use the Api; their posts
    /// and comments stay.
    /// </summary>
    // FR-03
    public void Lock(DateTimeOffset now)
    {
        IsActive = false;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    // FR-03
    public void Unlock(DateTimeOffset now)
    {
        IsActive = true;
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    /// <returns>True when the flag changed.</returns>
    public bool SetSystemAdmin(bool isSystemAdmin, DateTimeOffset now)
    {
        if (IsSystemAdmin == isSystemAdmin)
        {
            return false;
        }

        IsSystemAdmin = isSystemAdmin;
        UpdatedAt = Guard.Utc(now, nameof(now));
        return true;
    }

    public static User Create(string externalId, string email, string displayName, DateTimeOffset now) => new()
    {
        ExternalId = Guard.Text(externalId, MaxExternalIdLength, nameof(externalId)),
        Email = Guard.Text(email, MaxEmailLength, nameof(email)).ToLowerInvariant(),
        DisplayName = Guard.Text(displayName, MaxDisplayNameLength, nameof(displayName)),
        CreatedAt = Guard.Utc(now, nameof(now)),
        UpdatedAt = now,
    };
}
