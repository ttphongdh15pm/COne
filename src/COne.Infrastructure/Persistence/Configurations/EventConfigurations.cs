using COne.Domain.Communities;
using COne.Domain.Events;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class CalendarEventConfiguration : IEntityTypeConfiguration<CalendarEvent>
{
    public void Configure(EntityTypeBuilder<CalendarEvent> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("events", t => t.HasCheckConstraint("ck_events_ends_after_starts", "ends_at > starts_at"));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Title).HasMaxLength(CalendarEvent.MaxTitleLength);
        builder.Property(e => e.Location).HasMaxLength(CalendarEvent.MaxLocationLength);
        builder.Property(e => e.MeetingUrl).HasMaxLength(CalendarEvent.MaxMeetingUrlLength);
        builder.Property(e => e.TimeZoneId).HasMaxLength(CalendarEvent.MaxTimeZoneIdLength);
        builder.Property(e => e.RecurrenceRule).HasMaxLength(CalendarEvent.MaxRecurrenceRuleLength);
        builder.HasQueryFilter(e => e.DeletedAt == null);

        builder.HasOne<Community>().WithMany().HasForeignKey(e => e.CommunityId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.Restrict);

        // Calendar of a community by date range (FR-46).
        builder.HasIndex(e => new { e.CommunityId, e.StartsAt }).HasFilter("deleted_at IS NULL").HasDatabaseName("ix_events_community_calendar");
    }
}

public sealed class EventExceptionConfiguration : IEntityTypeConfiguration<EventException>
{
    public void Configure(EntityTypeBuilder<EventException> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("event_exceptions");
        builder.HasKey(x => x.Id);
        builder.HasOne<CalendarEvent>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.EventId, x.OriginalStartsAt }).IsUnique();
    }
}

public sealed class ReminderConfiguration : IEntityTypeConfiguration<Reminder>
{
    public void Configure(EntityTypeBuilder<Reminder> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("reminders");
        builder.HasKey(r => r.Id);
        builder.HasOne<CalendarEvent>().WithMany().HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => new { r.EventId, r.UserId, r.MinutesBefore }).IsUnique().AreNullsDistinct(false);
    }
}

public sealed class RsvpConfiguration : IEntityTypeConfiguration<Rsvp>
{
    public void Configure(EntityTypeBuilder<Rsvp> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("rsvps");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Response).HasConversion<string>().HasMaxLength(16);
        builder.HasOne<CalendarEvent>().WithMany().HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => new { r.EventId, r.UserId }).IsUnique();
    }
}
