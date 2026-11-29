namespace COne.Application.Jobs;

/// <summary>Daily clean-up (TS-10): idempotency keys are only needed while a job can still be retried.</summary>
public sealed class CleanupJobKeysJob(IIdempotencyStore store)
{
    public const string RecurringJobId = "cleanup-idempotency-keys";
    public static readonly TimeSpan KeepFor = TimeSpan.FromDays(30);

    public Task<int> RunAsync(CancellationToken cancellationToken) => store.RemoveOlderThanAsync(KeepFor, cancellationToken);
}
