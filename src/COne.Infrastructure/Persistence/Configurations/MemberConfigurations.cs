using COne.Domain.Communities;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
{
    public void Configure(EntityTypeBuilder<Invitation> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("invitations");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Role).HasConversion<string>().HasMaxLength(32);
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(32);

        builder.HasOne<Community>().WithMany().HasForeignKey(i => i.CommunityId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(i => i.InvitedBy).OnDelete(DeleteBehavior.Cascade);

        // At most one open invitation per person and community; "my invitations" by user.
        builder.HasIndex(i => new { i.CommunityId, i.UserId }).IsUnique().HasFilter("status = 'Pending'")
            .HasDatabaseName("ix_invitations_one_pending_per_user");
        builder.HasIndex(i => new { i.UserId, i.Status });
    }
}

public sealed class JoinRequestConfiguration : IEntityTypeConfiguration<JoinRequest>
{
    public void Configure(EntityTypeBuilder<JoinRequest> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("join_requests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(r => r.Message).HasMaxLength(JoinRequest.MaxMessageLength);

        builder.HasOne<Community>().WithMany().HasForeignKey(r => r.CommunityId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.DecidedBy).OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(r => new { r.CommunityId, r.UserId }).IsUnique().HasFilter("status = 'Pending'")
            .HasDatabaseName("ix_join_requests_one_pending_per_user");
        builder.HasIndex(r => new { r.CommunityId, r.Status });
    }
}
