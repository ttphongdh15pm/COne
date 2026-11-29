using COne.Domain.Bookmarks;
using COne.Domain.Communities;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class BookmarkConfiguration : IEntityTypeConfiguration<Bookmark>
{
    public void Configure(EntityTypeBuilder<Bookmark> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("bookmarks");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.TargetType).HasConversion<string>().HasMaxLength(16);
        builder.HasOne<User>().WithMany().HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Community>().WithMany().HasForeignKey(b => b.CommunityId).OnDelete(DeleteBehavior.Cascade);

        // TargetId points to a post, event or document, so it has no foreign key.
        builder.HasIndex(b => new { b.UserId, b.TargetType, b.TargetId }).IsUnique();
        builder.HasIndex(b => new { b.UserId, b.CreatedAt });
    }
}
