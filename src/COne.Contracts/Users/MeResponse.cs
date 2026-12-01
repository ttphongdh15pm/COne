namespace COne.Contracts.Users;

/// <summary>GET /api/me: the signed-in user.</summary>
/// <param name="IsSystemAdmin">Holds the Admin role in the current token (CT-013): the web shows the administration link.</param>
public sealed record MeResponse(Guid Id, string Email, string DisplayName, string Locale, string TimeZoneId, bool IsSystemAdmin = false);
