namespace COne.Contracts.Users;

/// <summary>GET /api/me: the signed-in user.</summary>
public sealed record MeResponse(Guid Id, string Email, string DisplayName, string Locale, string TimeZoneId);
