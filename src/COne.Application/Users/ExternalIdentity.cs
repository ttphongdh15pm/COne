namespace COne.Application.Users;

/// <summary>Who the identity provider says the caller is (claims "sub", "email", "name").</summary>
public sealed record ExternalIdentity(string Subject, string Email, string DisplayName, bool IsSystemAdmin = false);
