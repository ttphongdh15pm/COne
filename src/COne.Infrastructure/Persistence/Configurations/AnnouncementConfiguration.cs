using COne.Domain.Announcements;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("announcements");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Title).HasMaxLength(Announcement.MaxTitleLength).IsRequired();
        builder.Property(a => a.Importance).HasConversion<string>().HasMaxLength(16);
    }
}
