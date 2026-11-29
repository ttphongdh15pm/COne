using COne.Application.Files;

namespace COne.Api.Storage;

public static class StorageSetup
{
    /// <summary>Storage:Limits:* (CT-005). Defaults are provisional until CT-101.</summary>
    public static IServiceCollection AddUploadLimits(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection("Storage:Limits");
        var defaults = new UploadLimits();
        var blocked = section.GetSection("BlockedExtensions").Get<string[]>();
        services.AddSingleton(new UploadLimits
        {
            MaxFileSizeBytes = section.GetValue("MaxFileSizeBytes", defaults.MaxFileSizeBytes),
            MultipartThresholdBytes = section.GetValue("MultipartThresholdBytes", defaults.MultipartThresholdBytes),
            PartSizeBytes = Math.Max(section.GetValue("PartSizeBytes", defaults.PartSizeBytes), 5 * UploadLimits.MiB),
            UploadUrlLifetime = section.GetValue("UploadUrlLifetime", defaults.UploadUrlLifetime),
            DownloadUrlLifetime = section.GetValue("DownloadUrlLifetime", defaults.DownloadUrlLifetime),
            BlockedExtensions = blocked is { Length: > 0 } ? [.. blocked.Select(e => e.Trim().ToLowerInvariant())] : defaults.BlockedExtensions,
        });

        if (configuration.GetValue("Storage:EnsureBucketsOnStartup", true))
        {
            services.AddHostedService<BucketInitializer>();
        }

        return services;
    }
}

/// <summary>Creates the buckets when the Api starts; retries while the store is still starting, never stops the Api.</summary>
internal sealed partial class BucketInitializer(IFileStorage storage, ILogger<BucketInitializer> logger, TimeProvider timeProvider) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private const int MaxAttempts = 60;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        for (var attempt = 1; attempt <= MaxAttempts && !stoppingToken.IsCancellationRequested; attempt++)
        {
            try
            {
                await storage.EnsureBucketsAsync(stoppingToken);
                LogBucketsReady(logger);
                return;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogBucketsNotReady(logger, attempt, exception.Message);
                await Task.Delay(RetryDelay, timeProvider, stoppingToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "File storage buckets are ready")]
    private static partial void LogBucketsReady(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "File storage is not ready yet (attempt {Attempt}): {Reason}")]
    private static partial void LogBucketsNotReady(ILogger logger, int attempt, string reason);
}
