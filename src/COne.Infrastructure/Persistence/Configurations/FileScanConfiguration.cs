using COne.Domain.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class FileScanConfiguration : IEntityTypeConfiguration<FileScan>
{
    public void Configure(EntityTypeBuilder<FileScan> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("file_scans");
        builder.HasKey(s => s.StorageKey);
        builder.Property(s => s.StorageKey).HasMaxLength(FileScan.MaxStorageKeyLength);
        builder.Property(s => s.FileName).HasMaxLength(255);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(s => s.VirusName).HasMaxLength(FileScan.MaxVirusNameLength);
        builder.Property(s => s.LastError).HasMaxLength(FileScan.MaxErrorLength);
        builder.Ignore(s => s.IsDownloadable);

        // The sweep looks for pending scans that were queued long ago; the admin list goes by status.
        builder.HasIndex(s => s.QueuedAt).HasFilter("status = 'Pending'").HasDatabaseName("ix_file_scans_queued");
        builder.HasIndex(s => new { s.Status, s.CreatedAt }).HasDatabaseName("ix_file_scans_status");
    }
}
