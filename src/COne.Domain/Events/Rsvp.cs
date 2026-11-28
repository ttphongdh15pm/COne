using COne.Domain.Common;

namespace COne.Domain.Events;

/// <summary>FR-44: one answer per user per event.</summary>
public sealed class Rsvp : Entity
{
    private Rsvp()
    {
    }

    public Guid EventId { get; private set; }

    public Guid UserId { get; private set; }

    public RsvpResponse Response { get; private set; }

    public DateTimeOffset RespondedAt { get; private set; }

    public static Rsvp Create(Guid eventId, Guid userId, RsvpResponse response, DateTimeOffset now) => new()
    {
        EventId = Guard.NotEmpty(eventId, nameof(eventId)),
        UserId = Guard.NotEmpty(userId, nameof(userId)),
        Response = response,
        RespondedAt = Guard.Utc(now, nameof(now)),
    };

    public void Change(RsvpResponse response, DateTimeOffset now)
    {
        Response = response;
        RespondedAt = Guard.Utc(now, nameof(now));
    }
}
