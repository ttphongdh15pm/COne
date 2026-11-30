using COne.Domain.Common;

namespace COne.Domain.Files;

/// <summary>Where a file is in the virus scan (NFR-01, CT-104). Only <see cref="Clean"/> may be downloaded (TS-16).</summary>
public enum FileScanStatus
{
    Pending = 0,
    Clean = 1,

    /// <summary>A virus was found: the file was moved to the quarantine bucket.</summary>
    Infected = 2,

    /// <summary>The scan could not finish after every retry. Blocked until an admin scans it again (fail closed).</summary>
    Failed = 3,
}

/// <summary>The virus scan of one uploaded object, keyed by its storage key (CT-104).</summary>
public sealed class FileScan
{
    public const int MaxStorageKeyLength = 512;
    public const int MaxVirusNameLength = 200;
    public const int MaxErrorLength = 500;

    private FileScan()
    {
    }

    public string StorageKey { get; private set; } = string.Empty;

    /// <summary>The community the upload belongs to; empty for files outside a community.</summary>
    public Guid CommunityId { get; private set; }

    /// <summary>Who uploaded it; empty for files uploaded before CT-104 whose uploader is unknown.</summary>
    public Guid UploaderId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public FileScanStatus Status { get; private set; }

    public string? VirusName { get; private set; }

    public string? LastError { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ScannedAt { get; private set; }

    /// <summary>When a scan job was last queued for it (upload, sweep, rescan).</summary>
    public DateTimeOffset QueuedAt { get; private set; }

    public DateTimeOffset? LastAttemptAt { get; private set; }

    /// <summary>A running job holds the scan until then, so a second job for the same file does nothing.</summary>
    public DateTimeOffset? ClaimedUntil { get; private set; }

    public bool IsDownloadable => Status == FileScanStatus.Clean;

    public static FileScan Create(string storageKey, Guid communityId, Guid uploaderId, string fileName, DateTimeOffset now) => new()
    {
        StorageKey = Guard.Text(storageKey, MaxStorageKeyLength, nameof(storageKey)),
        CommunityId = communityId,
        UploaderId = uploaderId,
        FileName = Truncate(string.IsNullOrWhiteSpace(fileName) ? Path.GetFileName(storageKey) : fileName.Trim(), 255),
        Status = FileScanStatus.Pending,
        CreatedAt = Guard.Utc(now, nameof(now)),
        QueuedAt = now,
    };

    public void MarkClean(DateTimeOffset now)
    {
        Finish(now);
        Status = FileScanStatus.Clean;
        VirusName = null;
        LastError = null;
        ScannedAt = Guard.Utc(now, nameof(now));
    }

    public void MarkInfected(string virusName, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(virusName);
        Finish(now);
        Status = FileScanStatus.Infected;
        VirusName = Truncate(virusName.Trim(), MaxVirusNameLength);
        LastError = null;
        ScannedAt = Guard.Utc(now, nameof(now));
    }

    /// <summary>One attempt did not finish; the file stays pending and blocked, and is retried.</summary>
    public void RecordError(string error, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        Finish(now);
        LastError = Truncate(error, MaxErrorLength);
    }

    /// <summary>Every retry is used up: blocked for good until <see cref="Rescan"/>.</summary>
    public void MarkFailed(DateTimeOffset now)
    {
        if (Status == FileScanStatus.Pending)
        {
            Status = FileScanStatus.Failed;
            ScannedAt = Guard.Utc(now, nameof(now));
        }
    }

    /// <summary>An admin asks for a new scan of a failed file. An infected file stays in quarantine.</summary>
    public bool Rescan(DateTimeOffset now)
    {
        if (Status != FileScanStatus.Failed)
        {
            return false;
        }

        Status = FileScanStatus.Pending;
        Attempts = 0;
        ScannedAt = null;
        LastAttemptAt = null;
        ClaimedUntil = null;
        QueuedAt = Guard.Utc(now, nameof(now));
        return true;
    }

    /// <summary>The scan was queued again (sweep or rescan).</summary>
    public void Queued(DateTimeOffset now) => QueuedAt = Guard.Utc(now, nameof(now));

    // One attempt is over: count it and let the next job claim the scan.
    private void Finish(DateTimeOffset now)
    {
        Attempts++;
        LastAttemptAt = Guard.Utc(now, nameof(now));
        ClaimedUntil = null;
    }

    private static string Truncate(string value, int maxLength) => value.Length > maxLength ? value[..maxLength] : value;
}
