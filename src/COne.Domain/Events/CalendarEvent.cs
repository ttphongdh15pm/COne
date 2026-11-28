using COne.Domain.Common;

namespace COne.Domain.Events;

/// <summary>A community event (FR-40, FR-41). Table: events. Recurrence follows RFC 5545 (TS-12).</summary>
public sealed class CalendarEvent : Entity, ISoftDeletable
{
    public const int MaxTitleLength = 200;
    public const int MaxLocationLength = 500;
    public const int MaxMeetingUrlLength = 2048;
    public const int MaxRecurrenceRuleLength = 1000;
    public const int MaxTimeZoneIdLength = 64;

    private CalendarEvent()
    {
    }

    public Guid CommunityId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string DescriptionMarkdown { get; private set; } = string.Empty;

    public string? Location { get; private set; }

    public string? MeetingUrl { get; private set; }

    /// <summary>First occurrence, in UTC.</summary>
    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public bool IsAllDay { get; private set; }

    /// <summary>IANA zone the event was planned in; recurrences are expanded in this zone (DST-safe).</summary>
    public string TimeZoneId { get; private set; } = string.Empty;

    /// <summary>RRULE without the "RRULE:" prefix, or null for a one-off event.</summary>
    public string? RecurrenceRule { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static CalendarEvent Create(
        Guid communityId,
        string title,
        string descriptionMarkdown,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        bool isAllDay,
        string timeZoneId,
        string? recurrenceRule,
        Guid createdBy,
        DateTimeOffset now)
    {
        if (endsAt <= startsAt)
        {
            throw new ArgumentException("An event must end after it starts.", nameof(endsAt));
        }

        return new CalendarEvent
        {
            CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
            Title = Guard.Text(title, MaxTitleLength, nameof(title)),
            DescriptionMarkdown = descriptionMarkdown ?? string.Empty,
            StartsAt = Guard.Utc(startsAt, nameof(startsAt)),
            EndsAt = Guard.Utc(endsAt, nameof(endsAt)),
            IsAllDay = isAllDay,
            TimeZoneId = Guard.Text(timeZoneId, MaxTimeZoneIdLength, nameof(timeZoneId)),
            RecurrenceRule = Guard.OptionalText(recurrenceRule, MaxRecurrenceRuleLength, nameof(recurrenceRule)),
            CreatedBy = Guard.NotEmpty(createdBy, nameof(createdBy)),
            CreatedAt = Guard.Utc(now, nameof(now)),
            UpdatedAt = now,
        };
    }

    public void SetPlace(string? location, string? meetingUrl, DateTimeOffset now)
    {
        Location = Guard.OptionalText(location, MaxLocationLength, nameof(location));
        MeetingUrl = Guard.OptionalText(meetingUrl, MaxMeetingUrlLength, nameof(meetingUrl));
        UpdatedAt = Guard.Utc(now, nameof(now));
    }

    public void MarkDeleted(DateTimeOffset deletedAt)
    {
        DeletedAt = Guard.Utc(deletedAt, nameof(deletedAt));
        UpdatedAt = deletedAt;
    }
}
