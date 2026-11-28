using COne.Domain.Common;

namespace COne.Domain.Events;

/// <summary>FR-43: a reminder offset before each occurrence. UserId null = default for everyone in the audience.</summary>
public sealed class Reminder : Entity
{
    public const int MaxMinutesBefore = 60 * 24 * 30;

    private Reminder()
    {
    }

    public Guid EventId { get; private set; }

    public Guid? UserId { get; private set; }

    public int MinutesBefore { get; private set; }

    public static Reminder Create(Guid eventId, Guid? userId, int minutesBefore) => new()
    {
        EventId = Guard.NotEmpty(eventId, nameof(eventId)),
        UserId = userId is { } u ? Guard.NotEmpty(u, nameof(userId)) : null,
        MinutesBefore = minutesBefore is >= 0 and <= MaxMinutesBefore
            ? minutesBefore
            : throw new ArgumentOutOfRangeException(nameof(minutesBefore)),
    };
}
