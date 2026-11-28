using COne.Domain.Communities;
using COne.Domain.Documents;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class FolderConfiguration : IEntityTypeConfiguration<Folder>
{
    public void Configure(EntityTypeBuilder<Folder> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("folders");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Name).HasMaxLength(Folder.MaxNameLength);
        builder.HasOne<Community>().WithMany().HasForeignKey(f => f.CommunityId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Folder>().WithMany().HasForeignKey(f => f.ParentId).OnDelete(DeleteBehavior.Restrict);

        // Folder names are unique among siblings; NULLS NOT DISTINCT makes this hold for root folders too.
        builder.HasIndex(f => new { f.CommunityId, f.ParentId, f.Name }).IsUnique().AreNullsDistinct(false);
    }
}

public sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("documents");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Name).HasMaxLength(Document.MaxNameLength);
        builder.Property(d => d.ContentType).HasMaxLength(Document.MaxContentTypeLength);
        builder.Property(d => d.StorageKey).HasMaxLength(Document.MaxStorageKeyLength);
        builder.Property(d => d.ScanStatus).HasConversion<string>().HasMaxLength(16);
        builder.Ignore(d => d.CanBeDownloaded);
        builder.HasQueryFilter(d => d.DeletedAt == null);

        builder.HasOne<Community>().WithMany().HasForeignKey(d => d.CommunityId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Folder>().WithMany().HasForeignKey(d => d.FolderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(d => d.UploadedBy).OnDelete(DeleteBehavior.Restrict);

        // Folder listing (FR-31).
        builder.HasIndex(d => new { d.CommunityId, d.FolderId, d.Name }).HasFilter("deleted_at IS NULL").HasDatabaseName("ix_documents_folder_listing");
    }
}
