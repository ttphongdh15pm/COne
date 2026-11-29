namespace COne.Contracts.Posts;

public static class PostStatuses
{
    public const string Draft = "Draft";
    public const string Scheduled = "Scheduled";
    public const string Published = "Published";
}

/// <summary>Body is HTML from the rich text editor; the server cleans it (ADR-0006).</summary>
public sealed record CreatePostRequest(string Title, string? BodyHtml);

public sealed record UpdatePostRequest(string Title, string? BodyHtml);

/// <summary><see cref="DownloadUrl"/> is short-lived (5 minutes); fetch the post again for a new one.</summary>
public sealed record AttachmentResponse(Guid Id, string FileName, string ContentType, long SizeBytes, string? DownloadUrl);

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
    DateTimeOffset? ExpiresAt = null);

/// <summary>A future time (UTC or with an offset).</summary>
public sealed record SchedulePostRequest(DateTimeOffset PublishAt);

/// <summary>Null removes the end date.</summary>
public sealed record SetPostExpiryRequest(DateTimeOffset? ExpiresAt);
