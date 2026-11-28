using COne.Domain.Common;

namespace COne.Domain.Posts;

/// <summary>FR-50, FR-52: one emoji from one user on a post or comment.</summary>
public sealed class Reaction : Entity
{
    /// <summary>Enough for any Unicode emoji sequence (ZWJ sequences, skin tones).</summary>
    public const int MaxEmojiLength = 32;

    private Reaction()
    {
    }

    public ReactionTarget TargetType { get; private set; }

    public Guid TargetId { get; private set; }

    public Guid UserId { get; private set; }

    public string Emoji { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static Reaction Create(ReactionTarget targetType, Guid targetId, Guid userId, string emoji, DateTimeOffset now) => new()
    {
        TargetType = targetType,
        TargetId = Guard.NotEmpty(targetId, nameof(targetId)),
        UserId = Guard.NotEmpty(userId, nameof(userId)),
        Emoji = Guard.Text(emoji, MaxEmojiLength, nameof(emoji)),
        CreatedAt = Guard.Utc(now, nameof(now)),
    };
}
