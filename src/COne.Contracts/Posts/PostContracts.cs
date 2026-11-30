namespace COne.Contracts.Posts;

public static class PostStatuses
{
    public const string Draft = "Draft";
    public const string Scheduled = "Scheduled";
    public const string Published = "Published";
}

/// <summary>Importance levels (FR-26). Urgent posts always ask for read confirmation.</summary>
public static class PostImportances
{
    public const string Normal = "Normal";
    public const string Important = "Important";
    public const string Urgent = "Urgent";
}

/// <summary>
/// Body is HTML from the rich text editor; the server cleans it (ADR-0006). <see cref="RequiresReadConfirmation"/>: readers
/// are asked to press "Read" (FR-23). <see cref="Importance"/> is one of <see cref="PostImportances"/>; null means normal.
/// </summary>
public sealed record CreatePostRequest(string Title, string? BodyHtml, bool RequiresReadConfirmation = false, string? Importance = null);

/// <summary>Null options keep the current setting.</summary>
public sealed record UpdatePostRequest(string Title, string? BodyHtml, bool? RequiresReadConfirmation = null, string? Importance = null);

/// <summary>
/// <see cref="DownloadUrl"/> is short-lived (5 minutes; fetch the post again for a new one) and null until the virus scan
/// says clean (CT-104). <see cref="ScanStatus"/> is one of <see cref="FileScanStates"/>.
/// </summary>
public sealed record AttachmentResponse(
    Guid Id, string FileName, string ContentType, long SizeBytes, string? DownloadUrl, string ScanStatus);

/// <summary>Virus scan states of a file (CT-104). Only <see cref="Clean"/> files can be downloaded.</summary>
public static class FileScanStates
{
    public const string Pending = "Pending";
    public const string Clean = "Clean";
    public const string Infected = "Infected";
    public const string Failed = "Failed";
}

/// <summary><see cref="EditedAt"/> is set when the post changed after publishing ("Edited").</summary>
public sealed record PostResponse(
    Guid Id,
    Guid CommunityId,
    Guid ChannelId,
    Guid AuthorId,
    string AuthorName,
    string Title,
    string BodyHtml,
    string Status,
    string Importance,
    bool IsPinned,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? EditedAt,
    string? CoverImageUrl,
    IReadOnlyList<AttachmentResponse> Attachments,
    bool CanEdit,
    DateTimeOffset? ScheduledFor = null,
    DateTimeOffset? ExpiresAt = null,
    bool RequiresReadConfirmation = false,
    bool ConfirmedByMe = false,
    bool CanViewReadStats = false,
    IReadOnlyList<ReactionResponse>? Reactions = null,
    bool CanReact = false,
    bool SavedByMe = false,
    string? CoverScanStatus = null,
    bool IsHidden = false,
    bool CanReport = false,
    bool CanUnhide = false,
    string? CommunityName = null);

/// <summary>
/// One emoji on a post or comment (CT-071). <see cref="People"/> holds up to 20 names, the current user first;
/// <see cref="Count"/> tells how many reacted in total.
/// </summary>
public sealed record ReactionResponse(string Emoji, int Count, bool Mine, IReadOnlyList<string> People);

public sealed record ToggleReactionRequest(string Emoji);

/// <summary>A member who should read the post (FR-23).</summary>
public sealed record ReaderResponse(Guid UserId, string DisplayName, string Email, DateTimeOffset? ViewedAt, DateTimeOffset? ConfirmedAt);

/// <summary>Read statistics for the author or moderators. <see cref="NextReminderAt"/> is set while a reminder is not yet allowed.</summary>
public sealed record ReadStatsResponse(
    Guid PostId,
    bool RequiresReadConfirmation,
    int Audience,
    int Viewed,
    int Confirmed,
    IReadOnlyList<ReaderResponse> NotConfirmed,
    DateTimeOffset? LastReminderAt,
    DateTimeOffset? NextReminderAt);

/// <summary>Important and urgent posts the user has not opened yet (FR-27).</summary>
public sealed record UnreadCountResponse(int Count);

public sealed record ReminderResponse(int Reminded, DateTimeOffset? NextReminderAt);

/// <summary>A future time (UTC or with an offset).</summary>
public sealed record SchedulePostRequest(DateTimeOffset PublishAt);

/// <summary>Null removes the end date.</summary>
public sealed record SetPostExpiryRequest(DateTimeOffset? ExpiresAt);
