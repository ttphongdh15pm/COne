using COne.Domain.Moderation;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class ContentReportConfiguration : IEntityTypeConfiguration<ContentReport>
{
    public void Configure(EntityTypeBuilder<ContentReport> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("content_reports");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.TargetType).HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Reason).HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Outcome).HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Note).HasMaxLength(ContentReport.MaxNoteLength);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.Cascade);

        // The queue: open reports per community; and one open report per reporter and item.
        builder.HasIndex(r => new { r.CommunityId, r.CreatedAt }).HasFilter("status = 'Open'").HasDatabaseName("ix_content_reports_queue");
        builder.HasIndex(r => new { r.ReporterId, r.TargetType, r.TargetId })
            .IsUnique()
            .HasFilter("status = 'Open'")
            .HasDatabaseName("ux_content_reports_open");
    }
}
