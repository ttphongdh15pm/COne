namespace COne.Contracts.Users;

/// <summary>Status filter values of the user administration page (CT-013).</summary>
public static class UserStatuses
{
    public const string Active = "Active";
    public const string Locked = "Locked";

    public static readonly IReadOnlyList<string> All = [Active, Locked];
}

/// <summary>A Keycloak account on the user administration page (CT-013).</summary>
/// <param name="Id">The Keycloak user id, used in the admin routes.</param>
/// <param name="Status"><see cref="UserStatuses"/>.</param>
/// <param name="HasSignedIn">False until the person signs in to COne for the first time.</param>
/// <param name="IsSelf">The admin looking at the list; they cannot lock themselves.</param>
/// <param name="PartlyLocked">
/// Keycloak and COne disagree (a lock or unlock failed half-way): the account counts as locked, and locking or unlocking
/// again repairs it.
/// </param>
public sealed record AdminUserResponse(
    string Id, string Username, string Email, string DisplayName, string Status, bool IsAdmin, bool HasSignedIn, bool IsSelf,
    bool PartlyLocked = false);
