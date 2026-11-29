using System.Linq.Expressions;

namespace COne.Application.Jobs;

/// <summary>
/// Port for background jobs (CT-006, TS-10), implemented with Hangfire on PostgreSQL. Jobs are public methods on
/// classes resolved from dependency injection; arguments are stored as JSON, so pass ids, not entities.
/// Every job must be idempotent: use <see cref="IdempotencyStoreExtensions.RunOnceAsync"/> for side effects.
/// </summary>
public interface IBackgroundJobs
{
    /// <summary>Runs as soon as a worker is free. Returns the job id.</summary>
    string Enqueue<TJob>(Expression<Func<TJob, Task>> job);

    /// <summary>Runs at <paramref name="at"/> (UTC), within a minute. Returns the job id.</summary>
    string Schedule<TJob>(Expression<Func<TJob, Task>> job, DateTimeOffset at);

    /// <summary>Cancels a job that has not started; false when it is unknown or already finished.</summary>
    bool Cancel(string jobId);
}
