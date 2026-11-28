namespace COne.Application.Authorization;

/// <summary>The signed-in user as the application sees it: local user id and the system admin role.</summary>
public sealed record CurrentUser(Guid UserId, bool IsSystemAdmin);
