using COne.Domain.Notifications;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Type).HasMaxLength(Notification.MaxTypeLength);
        builder.Property(n => n.Title).HasMaxLength(Notification.MaxTitleLength);
        builder.Property(n => n.TargetType).HasMaxLength(Notification.MaxTargetTypeLength);
        builder.Property(n => n.Context).HasMaxLength(Notification.MaxContextLength);
        builder.Property(n => n.Priority).HasConversion<string>().HasMaxLength(16);
        builder.HasMany(n => n.Deliveries).WithOne().HasForeignKey(d => d.NotificationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(n => n.Deliveries).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasOne<User>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);

        // Notification centre: newest first, plus the unread badge count (CT-081).
        builder.HasIndex(n => new { n.UserId, n.CreatedAt }).IsDescending(false, true).HasDatabaseName("ix_notifications_user_inbox");
        builder.HasIndex(n => n.UserId).HasFilter("read_at IS NULL").HasDatabaseName("ix_notifications_user_unread");

        // Finding who already has a notification for a target (fan-out, reminders).
        builder.HasIndex(n => new { n.UserId, n.Type, n.TargetId }).HasDatabaseName("ix_notifications_user_type_target");

        // CT-080: one new-post notification per member and post, even when two fan-out runs overlap.
        builder.HasIndex(n => new { n.UserId, n.TargetId })
            .IsUnique()
            .HasFilter("type IN ('post.published', 'post.important', 'post.urgent')")
            .HasDatabaseName("ux_notifications_post_announcement");
    }
}

public sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("notification_deliveries");
        builder.HasKey(d => d.Id);

        // Ids come from the domain; a delivery added to a tracked notification (email, part 2) is then saved as new.
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Channel).HasConversion<string>().HasMaxLength(16);
        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(d => d.LastError).HasMaxLength(NotificationDelivery.MaxErrorLength);
        builder.HasIndex(d => new { d.NotificationId, d.Channel }).IsUnique().HasDatabaseName("ux_notification_deliveries_channel");

        // Senders pick up what is still waiting per channel (email in CT-080 part 2).
        builder.HasIndex(d => new { d.Channel, d.CreatedAt }).HasFilter("status = 'Pending'").HasDatabaseName("ix_notification_deliveries_pending");
    }
}

public sealed class NotificationOptOutConfiguration : IEntityTypeConfiguration<NotificationOptOut>
{
    public void Configure(EntityTypeBuilder<NotificationOptOut> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("notification_opt_outs");
        builder.HasKey(o => new { o.UserId, o.Type, o.Channel });
        builder.Property(o => o.Type).HasMaxLength(Notification.MaxTypeLength);
        builder.Property(o => o.Channel).HasConversion<string>().HasMaxLength(16);
        builder.HasOne<User>().WithMany().HasForeignKey(o => o.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
