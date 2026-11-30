using COne.Application.Files;
using COne.Application.Jobs;
using Microsoft.Extensions.Logging;

namespace COne.Infrastructure.Antivirus;

/// <summary>Queues the scan of a finished upload (CT-104). If queueing fails, the 5-minute sweep queues it later.</summary>
public sealed partial class HangfireFileScanScheduler(IBackgroundJobs jobs, ILogger<HangfireFileScanScheduler> logger) : IFileScanScheduler
{
    public void Scan(string storageKey)
    {
        try
        {
            jobs.Enqueue<FileScanJob>(job => job.ScanAsync(storageKey, CancellationToken.None));
        }
        catch (Exception exception)
        {
            LogEnqueueFailed(logger, exception.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not queue a virus scan; the sweep will: {Reason}")]
    private static partial void LogEnqueueFailed(ILogger logger, string reason);
}
