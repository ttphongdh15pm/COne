using COne.Domain.Communities;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class CommunityConfiguration : IEntityTypeConfiguration<Community>
{
    public void Configure(EntityTypeBuilder<Community> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("communities");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).HasMaxLength(Community.MaxNameLength);
        builder.Property(c => c.Slug).HasMaxLength(Community.MaxSlugLength);
        builder.Property(c => c.Description).HasMaxLength(Community.MaxDescriptionLength);
        builder.Property(c => c.Visibility).HasConversion<string>().HasMaxLength(32);
        builder.Property(c => c.CoverImageKey).HasMaxLength(Community.MaxCoverImageKeyLength);

        builder.HasOne<User>().WithMany().HasForeignKey(c => c.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.Slug).IsUnique();
    }
}

public sealed class ChannelConfiguration : IEntityTypeConfiguration<Channel>
{
    public void Configure(EntityTypeBuilder<Channel> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("channels");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).HasMaxLength(Channel.MaxNameLength);

        builder.HasOne<Community>().WithMany().HasForeignKey(c => c.CommunityId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => new { c.CommunityId, c.Name }).IsUnique();

        // Exactly one default channel per community.
        builder.HasIndex(c => c.CommunityId).IsUnique().HasFilter("is_default").HasDatabaseName("ix_channels_one_default_per_community");
    }
}

public sealed class MembershipConfiguration : IEntityTypeConfiguration<Membership>
{
    public void Configure(EntityTypeBuilder<Membership> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("memberships");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Role).HasConversion<string>().HasMaxLength(32);

        builder.HasOne<Community>().WithMany().HasForeignKey(m => m.CommunityId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);

        // Member list of a community, and "my communities" for a user.
        builder.HasIndex(m => new { m.CommunityId, m.UserId }).IsUnique();
        builder.HasIndex(m => m.UserId);
    }
}
