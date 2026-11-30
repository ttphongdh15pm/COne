namespace COne.Contracts.Communities;

/// <summary>Visibility values: "Public", "Private", "InviteOnly" (FR-10).</summary>
public static class CommunityVisibilities
{
    public const string Public = "Public";
    public const string Private = "Private";
    public const string InviteOnly = "InviteOnly";
}

/// <summary>
/// Role values: "Owner", "Moderator", "Member", "Guest"; null when not a member. <see cref="CoverScanStatus"/> is the virus
/// scan state of the cover (a <c>FileScanStates</c> value) or null without a cover; <see cref="CoverImageUrl"/> stays null
/// until it is clean (CT-104).
/// </summary>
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
    string? CoverImageUrl = null,
    string? CoverScanStatus = null);

public sealed record CreateCommunityRequest(string Name, string? Description, string Visibility);

public sealed record UpdateCommunityRequest(string Name, string? Description, string Visibility);
