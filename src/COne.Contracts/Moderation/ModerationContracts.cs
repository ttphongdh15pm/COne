namespace COne.Contracts.Moderation;

/// <summary>Report reasons (CT-100); <see cref="Other"/> needs a note.</summary>
public static class ReportReasons
{
    public const string Spam = "Spam";
    public const string Harassment = "Harassment";
    public const string Inappropriate = "Inappropriate";
    public const string Misinformation = "Misinformation";
    public const string Other = "Other";

    public static readonly IReadOnlyList<string> All = [Spam, Harassment, Inappropriate, Misinformation, Other];
}

public static class ReportTargets
{
    public const string Post = "Post";
    public const string Comment = "Comment";
}

/// <summary>What a moderator does with a reported item; a warning can go with any of them.</summary>
public static class ModerationActions
{
    public const string Keep = "Keep";
    public const string Hide = "Hide";
    public const string Delete = "Delete";
}

public sealed record CreateReportRequest(string Reason, string? Note);

public sealed record ReportReasonCount(string Reason, int Count);

/// <summary>
/// One item in the moderators' queue. Who reported it is not shown, only the reasons and notes (CT-100).
/// <see cref="CommentHtml"/> is the reported comment, cleaned HTML; null for a post.
/// </summary>
public sealed record ReportQueueItemResponse(
    string TargetType,
    Guid TargetId,
    Guid PostId,
    string PostTitle,
    string? CommentHtml,
    Guid AuthorId,
    string AuthorName,
    bool IsHidden,
    int ReportCount,
    IReadOnlyList<ReportReasonCount> Reasons,
    IReadOnlyList<string> Notes,
    DateTimeOffset FirstReportedAt);

/// <param name="Warning">Optional message to the author, at most 200 characters.</param>
public sealed record ResolveReportRequest(string TargetType, Guid PostId, Guid? CommentId, string Action, string? Warning);

public sealed record ReportCountResponse(int Open);
