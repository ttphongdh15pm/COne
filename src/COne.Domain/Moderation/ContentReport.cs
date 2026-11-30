using COne.Domain.Common;

namespace COne.Domain.Moderation;

/// <summary>What a report is about (FR-80, CT-100).</summary>
public enum ReportTarget
{
    Post = 0,
    Comment = 1,
}

/// <summary>The fixed list of reasons; <see cref="Other"/> needs a note.</summary>
public enum ReportReason
{
    Spam = 0,
    Harassment = 1,
    Inappropriate = 2,
    Misinformation = 3,
    Other = 4,
}

public enum ReportStatus
{
    Open = 0,
    Resolved = 1,
}

/// <summary>What the moderator did. The reporter only learns whether it was <see cref="Kept"/> or not (the user's decision).</summary>
public enum ModerationOutcome
{
    Kept = 0,
    Hidden = 1,
    Deleted = 2,

    /// <summary>Kept, but the author was warned.</summary>
    Warned = 3,
}

/// <summary>One member's report of a post or comment (FR-80, CT-100). Reports of the same item are handled together.</summary>
public sealed class ContentReport : Entity
{
    public const int MaxNoteLength = 500;

    private ContentReport()
    {
    }

    public Guid CommunityId { get; private set; }

    public ReportTarget TargetType { get; private set; }

    public Guid TargetId { get; private set; }

    /// <summary>The post itself, or the post a reported comment belongs to.</summary>
    public Guid PostId { get; private set; }

    public Guid ReporterId { get; private set; }

    public ReportReason Reason { get; private set; }

    public string? Note { get; private set; }

    public ReportStatus Status { get; private set; }

    public ModerationOutcome? Outcome { get; private set; }

    public Guid? ResolvedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public static ContentReport Create(
        Guid communityId, ReportTarget targetType, Guid targetId, Guid postId, Guid reporterId, ReportReason reason, string? note, DateTimeOffset now)
    {
        if (!Enum.IsDefined(targetType))
        {
            throw new ArgumentOutOfRangeException(nameof(targetType));
        }

        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentOutOfRangeException(nameof(reason));
        }

        var cleanNote = Guard.OptionalText(note, MaxNoteLength, nameof(note));

        // FR-80: "Other" says nothing on its own.
        if (reason == ReportReason.Other && cleanNote is null)
        {
            throw new ArgumentException("A report for another reason needs a note.", nameof(note));
        }

        return new ContentReport
        {
            CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
            TargetType = targetType,
            TargetId = Guard.NotEmpty(targetId, nameof(targetId)),
            PostId = Guard.NotEmpty(postId, nameof(postId)),
            ReporterId = Guard.NotEmpty(reporterId, nameof(reporterId)),
            Reason = reason,
            Note = cleanNote,
            Status = ReportStatus.Open,
            CreatedAt = Guard.Utc(now, nameof(now)),
        };
    }

    public void Resolve(ModerationOutcome outcome, Guid moderatorId, DateTimeOffset now)
    {
        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        if (Status == ReportStatus.Resolved)
        {
            return;
        }

        Status = ReportStatus.Resolved;
        Outcome = outcome;
        ResolvedBy = Guard.NotEmpty(moderatorId, nameof(moderatorId));
        ResolvedAt = Guard.Utc(now, nameof(now));
    }

    /// <summary>What the reporter is told: something was done, or no rule was broken.</summary>
    public bool ActionTaken => Outcome is not null and not ModerationOutcome.Kept;
}
