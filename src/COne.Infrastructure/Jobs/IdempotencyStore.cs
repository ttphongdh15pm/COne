using COne.Application.Jobs;
using COne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Jobs;

/// <summary>Claims are rows in job_idempotency_keys; the primary key makes a second claim a no-op.</summary>
internal sealed class IdempotencyStore(AppDbContext context, TimeProvider timeProvider) : IIdempotencyStore
{
    public async Task<bool> TryClaimAsync(string key, CancellationToken cancellationToken)
    {
        Check(key);
        var now = timeProvider.GetUtcNow();
        var inserted = await context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO job_idempotency_keys (key, created_at) VALUES ({key}, {now}) ON CONFLICT (key) DO NOTHING", cancellationToken);
        return inserted == 1;
    }

    public async Task ReleaseAsync(string key, CancellationToken cancellationToken)
    {
        Check(key);
        await context.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM job_idempotency_keys WHERE key = {key}", cancellationToken);
    }

    public Task<int> RemoveOlderThanAsync(TimeSpan age, CancellationToken cancellationToken)
    {
        var before = timeProvider.GetUtcNow() - age;
        return context.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM job_idempotency_keys WHERE created_at < {before}", cancellationToken);
    }

    private static void Check(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(key.Length, IIdempotencyStore.MaxKeyLength, nameof(key));
    }
}

/// <summary>Row of job_idempotency_keys; only mapped so that migrations create the table.</summary>
public sealed class JobIdempotencyKey
{
    public string Key { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
