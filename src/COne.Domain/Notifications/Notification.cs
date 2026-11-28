using COne.Domain.Common;

namespace COne.Domain.Notifications;

/// <summary>An in-app notification for one user (FR-60, CT-081).</summary>
public sealed class Notification : Entity
{
    public const int MaxTypeLength = 64;
    public const int MaxTitleLength = 300;
    public const int MaxTargetTypeLength = 64;

    private Notification()
    {
    }

    public Guid UserId { get; private set; }

    /// <summary>For example "post.published", "event.reminder", "comment.mention".</summary>
    public string Type { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string? TargetType { get; private set; }

    public Guid? TargetId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public static Notification Create(Guid userId, string type, string title, string? targetType, Guid? targetId, DateTimeOffset now) => new()
    {
        UserId = Guard.NotEmpty(userId, nameof(userId)),
        Type = Guard.Text(type, MaxTypeLength, nameof(type)),
        Title = Guard.Text(title, MaxTitleLength, nameof(title)),
        TargetType = Guard.OptionalText(targetType, MaxTargetTypeLength, nameof(targetType)),
        TargetId = targetId,
        CreatedAt = Guard.Utc(now, nameof(now)),
    };

    public void MarkRead(DateTimeOffset now) => ReadAt ??= Guard.Utc(now, nameof(now));
}
