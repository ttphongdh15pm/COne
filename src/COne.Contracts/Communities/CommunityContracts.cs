namespace COne.Contracts.Communities;

/// <summary>Visibility values: "Public", "Private", "InviteOnly" (FR-10).</summary>
public static class CommunityVisibilities
{
    public const string Public = "Public";
    public const string Private = "Private";
    public const string InviteOnly = "InviteOnly";
}

/// <summary>Role values: "Owner", "Moderator", "Member", "Guest"; null when not a member.</summary>
public sealed record CommunityResponse(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    string Visibility,
    bool IsArchived,
    string? MyRole,
    Guid? DefaultChannelId,
    bool JoinRequestPending = false,
    string? CoverImageUrl = null);

public sealed record CreateCommunityRequest(string Name, string? Description, string Visibility);

public sealed record UpdateCommunityRequest(string Name, string? Description, string Visibility);
