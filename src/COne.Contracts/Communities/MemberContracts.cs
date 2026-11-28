namespace COne.Contracts.Communities;

/// <summary>Role values used in requests and responses.</summary>
public static class MembershipRoles
{
    public const string Owner = "Owner";
    public const string Moderator = "Moderator";
    public const string Member = "Member";
    public const string Guest = "Guest";
}

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public sealed record MemberResponse(Guid UserId, string DisplayName, string Email, string Role, DateTimeOffset? ExpiresAt, DateTimeOffset JoinedAt);

/// <summary>ExpiresAt is required for "Guest" and must be empty for other roles.</summary>
public sealed record ChangeRoleRequest(string Role, DateTimeOffset? ExpiresAt);

/// <summary>Emails of people who already have an account; lists may be pasted (comma, semicolon, space or new line).</summary>
public sealed record InviteMembersRequest(IReadOnlyList<string> Emails, string Role, DateTimeOffset? ExpiresAt);

public sealed record InviteMembersResponse(
    IReadOnlyList<string> Invited,
    IReadOnlyList<string> NotFound,
    IReadOnlyList<string> AlreadyMembers,
    IReadOnlyList<string> AlreadyInvited);

public sealed record InvitationResponse(
    Guid Id, Guid UserId, string DisplayName, string Email, string Role, DateTimeOffset? ExpiresAt, DateTimeOffset CreatedAt);

public sealed record MyInvitationResponse(
    Guid Id, Guid CommunityId, string CommunityName, string Role, DateTimeOffset? ExpiresAt, string InvitedByName, DateTimeOffset CreatedAt);

public sealed record CreateJoinRequestRequest(string? Message);

public sealed record JoinRequestResponse(Guid Id, Guid UserId, string DisplayName, string Email, string? Message, DateTimeOffset CreatedAt);

public sealed record UserSummaryResponse(Guid Id, string DisplayName, string Email);
