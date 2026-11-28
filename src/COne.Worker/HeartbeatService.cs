namespace COne.Worker;

/// <summary>Placeholder background service that proves the worker runs. Replace with Hangfire in CT-006.</summary>
public sealed partial class HeartbeatService(ILogger<HeartbeatService> logger, TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), timeProvider);
        do
        {
            LogHeartbeat(logger, timeProvider.GetUtcNow());
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker heartbeat at {Time}")]
    private static partial void LogHeartbeat(ILogger logger, DateTimeOffset time);
}
