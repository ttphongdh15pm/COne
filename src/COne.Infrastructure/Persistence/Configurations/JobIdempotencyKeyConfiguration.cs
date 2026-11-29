using COne.Application.Jobs;
using COne.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace COne.Infrastructure.Persistence.Configurations;

public sealed class JobIdempotencyKeyConfiguration : IEntityTypeConfiguration<JobIdempotencyKey>
{
    public void Configure(EntityTypeBuilder<JobIdempotencyKey> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("job_idempotency_keys");
        builder.HasKey(k => k.Key);
        builder.Property(k => k.Key).HasMaxLength(IIdempotencyStore.MaxKeyLength);
        builder.HasIndex(k => k.CreatedAt);
    }
}
