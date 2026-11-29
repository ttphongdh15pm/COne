namespace COne.Application.Files;

/// <summary>
/// Storage:Limits (CT-005). Defaults are provisional until CT-101 settles them; every value is configurable.
/// Single uploads up to the multipart threshold, larger files in parts (TS-9).
/// </summary>
public sealed record UploadLimits
{
    public const long MiB = 1024 * 1024;

    public long MaxFileSizeBytes { get; init; } = 100 * MiB;

    public long MultipartThresholdBytes { get; init; } = 50 * MiB;

    /// <summary>S3 needs parts of at least 5 MiB, except the last one.</summary>
    public long PartSizeBytes { get; init; } = 16 * MiB;

    public TimeSpan UploadUrlLifetime { get; init; } = TimeSpan.FromMinutes(15);

    public TimeSpan DownloadUrlLifetime { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Lower case, with the dot.</summary>
    public IReadOnlyCollection<string> BlockedExtensions { get; init; } =
        [".exe", ".dll", ".bat", ".cmd", ".com", ".msi", ".scr", ".ps1", ".vbs", ".js", ".jar", ".sh"];
}

/// <summary>
/// What a kind of upload accepts (for example a community cover image): its own size cap and content types.
/// The name is the first part of the storage key.
/// </summary>
public sealed record UploadPurpose(string Name, long? MaxFileSizeBytes = null, IReadOnlyCollection<string>? AllowedContentTypes = null);
