using Hangfire.States;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;

namespace COne.Infrastructure.Jobs;

/// <summary>
/// Raises an error-level log entry when a job ends in Failed after its retries (TS-10 "cảnh báo"); monitoring
/// alerts on error logs (TS-14). The job stays visible on the dashboard, where an admin can retry it.
/// </summary>
public sealed partial class JobFailureAlertFilter(ILogger<JobFailureAlertFilter> logger) : IApplyStateFilter
{
    public void OnStateApplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.NewState is FailedState failed)
        {
            var job = context.BackgroundJob.Job;
            LogJobFailed(logger, context.BackgroundJob.Id, $"{job?.Type.Name}.{job?.Method.Name}", failed.Exception?.GetType().Name ?? "unknown");
        }
    }

    public void OnStateUnapplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
    }

    [LoggerMessage(Level = LogLevel.Error, EventId = 6001, Message = "Background job {JobId} ({Job}) failed after its retries: {Error}")]
    private static partial void LogJobFailed(ILogger logger, string jobId, string job, string error);
}
