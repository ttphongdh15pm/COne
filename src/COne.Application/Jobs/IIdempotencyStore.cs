namespace COne.Application.Jobs;

/// <summary>
/// Remembers which side effects already happened, so a job that runs again (retry, second worker) does not repeat them
/// (TS-10: key such as "notification:{id}:{userId}:{channel}").
/// </summary>
public interface IIdempotencyStore
{
    public const int MaxKeyLength = 200;

    /// <summary>Claims the key; false when it was claimed before.</summary>
    Task<bool> TryClaimAsync(string key, CancellationToken cancellationToken);

    /// <summary>Gives a claim back, so the work can be tried again.</summary>
    Task ReleaseAsync(string key, CancellationToken cancellationToken);

    /// <summary>Forgets claims older than the given age (daily clean-up). Returns how many were removed.</summary>
    Task<int> RemoveOlderThanAsync(TimeSpan age, CancellationToken cancellationToken);
}

public static class IdempotencyStoreExtensions
{
    /// <summary>
    /// Runs <paramref name="action"/> once per key. When it throws, the claim is released and the exception rethrown,
    /// so the job's retry can do the work. Returns false when the work was already done.
    /// </summary>
    public static async Task<bool> RunOnceAsync(this IIdempotencyStore store, string key, Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(action);
        if (!await store.TryClaimAsync(key, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        try
        {
            await action(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            await store.ReleaseAsync(key, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }
}
