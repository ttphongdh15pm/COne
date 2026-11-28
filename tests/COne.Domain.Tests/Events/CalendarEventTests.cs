using COne.Domain.Events;

namespace COne.Domain.Tests.Events;

public sealed class CalendarEventTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);

    private static CalendarEvent Create(DateTimeOffset startsAt, DateTimeOffset endsAt, string? rrule = null) =>
        CalendarEvent.Create(Guid.CreateVersion7(), "Họp giao ban", "", startsAt, endsAt, false, "Asia/Ho_Chi_Minh", rrule, Guid.CreateVersion7(), Now);

    [Fact]
    public void Event_must_end_after_it_starts()
    {
        Should.Throw<ArgumentException>(() => Create(Now.AddDays(1), Now.AddDays(1)));
    }

    [Fact]
    public void Blank_recurrence_rule_means_one_off_event()
    {
        Create(Now.AddDays(1), Now.AddDays(1).AddHours(1), "  ").RecurrenceRule.ShouldBeNull();
    }

    [Fact]
    public void Recurrence_rule_is_kept()
    {
        Create(Now.AddDays(1), Now.AddDays(1).AddHours(1), "FREQ=WEEKLY;BYDAY=MO").RecurrenceRule.ShouldBe("FREQ=WEEKLY;BYDAY=MO");
    }

    [Fact]
    public void Moved_occurrence_must_end_after_it_starts()
    {
        Should.Throw<ArgumentException>(() => EventException.Move(Guid.CreateVersion7(), Now, Now.AddHours(2), Now.AddHours(1)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(Reminder.MaxMinutesBefore + 1)]
    public void Reminder_offset_must_be_in_range(int minutesBefore)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Reminder.Create(Guid.CreateVersion7(), null, minutesBefore));
    }
}
