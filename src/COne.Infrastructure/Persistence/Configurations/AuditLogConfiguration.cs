using COne.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("audit_logs");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Action).HasMaxLength(AuditLog.MaxActionLength);
        builder.Property(a => a.EntityType).HasMaxLength(AuditLog.MaxEntityTypeLength);
        builder.Property(a => a.IpAddress).HasMaxLength(AuditLog.MaxIpAddressLength);
        builder.Property(a => a.Changes).HasColumnType("jsonb");

        // No foreign keys: audit rows must outlive the rows they describe.
        builder.HasIndex(a => new { a.EntityType, a.EntityId, a.OccurredAt }).HasDatabaseName("ix_audit_logs_entity");
        builder.HasIndex(a => new { a.ActorId, a.OccurredAt }).HasDatabaseName("ix_audit_logs_actor");
    }
}
