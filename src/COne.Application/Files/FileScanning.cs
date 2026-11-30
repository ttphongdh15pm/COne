using COne.Application.Authorization;
using COne.Application.Jobs;
using COne.Domain.Files;
using COne.Domain.Notifications;

namespace COne.Application.Files;

/// <summary>
/// The outcome of one virus scan. <see cref="Incomplete"/>: the scanner could not look at everything (an encrypted file, or
/// an archive above the scan limits), so the file is blocked as if the scan failed (fail closed, the user's decision).
/// </summary>
public sealed record VirusScanResult(bool Infected, string? VirusName, bool Incomplete = false)
{
    public static readonly VirusScanResult Clean = new(false, null);
}

/// <summary>A virus scanner (ClamAV in the stack, CT-104). Throws when it cannot give an answer.</summary>
public interface IVirusScanner
{
    Task<VirusScanResult> ScanAsync(Stream content, CancellationToken cancellationToken);
}

/// <summary>Queues the scan of an uploaded file (implemented with Hangfire).</summary>
public interface IFileScanScheduler
{
    void Scan(string storageKey);
}

public sealed class NullFileScanScheduler : IFileScanScheduler
{
    public void Scan(string storageKey)
    {
    }
}

/// <summary>Port implemented in Infrastructure (CT-104).</summary>
public interface IFileScanRepository
{
    /// <summary>Tracked.</summary>
    Task<FileScan?> FindAsync(string storageKey, CancellationToken cancellationToken);

    /// <summary>The status of each key that has a scan; keys without one are left out.</summary>
    Task<IReadOnlyDictionary<string, FileScanStatus>> StatusesAsync(IReadOnlyCollection<string> storageKeys, CancellationToken cancellationToken);

    /// <summary>Adds the scan unless the key already has one.</summary>
    Task AddAsync(FileScan scan, CancellationToken cancellationToken);

    /// <summary>
    /// Atomically lets one job work on a pending scan until <paramref name="claimUntil"/>. False when it is not pending or
    /// another job holds it: then the caller must do nothing.
    /// </summary>
    Task<bool> TryClaimAsync(string storageKey, DateTimeOffset now, DateTimeOffset claimUntil, CancellationToken cancellationToken);

    /// <summary>
    /// Pending scans that no job holds, that were queued before <paramref name="queuedBefore"/> and whose last attempt was
    /// before <paramref name="lastAttemptBefore"/> (so no Hangfire retry is still due); marks them queued at <paramref name="now"/>.
    /// </summary>
    Task<IReadOnlyList<string>> TakeStalePendingAsync(
        DateTimeOffset now, DateTimeOffset queuedBefore, DateTimeOffset lastAttemptBefore, int take, CancellationToken cancellationToken);

    /// <summary>
    /// Gives every file the app refers to (attachments, post and community covers) a pending scan when it has none, for
    /// example files uploaded before CT-104. Returns how many were added.
    /// </summary>
    Task<int> AddMissingAsync(DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<FileScan>> ListByStatusAsync(FileScanStatus status, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListSystemAdminsAsync(CancellationToken cancellationToken);

    Task<string?> FindCommunityNameAsync(Guid communityId, CancellationToken cancellationToken);

    void AddNotification(Notification notification);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public static class FileScanNotificationTypes
{
    /// <summary>To the uploader: their file was blocked.</summary>
    public const string Infected = "file.infected";

    /// <summary>To every system admin: a file was quarantined.</summary>
    public const string InfectedAdmin = "file.infected.admin";

    /// <summary>To every system admin: a file could not be scanned and stays blocked until rescanned.</summary>
    public const string ScanFailed = "file.scan.failed";

    public const string CommunityTarget = "community";
}

/// <summary>
/// NFR-01, CT-104: scans one uploaded file in the Worker. Clean files become downloadable; infected ones move to the
/// quarantine bucket and the uploader and the system admins are told. An attempt that cannot finish throws, so Hangfire
/// retries it (TS-10); after <see cref="MaxAttempts"/> the file stays blocked as failed and the admins are told.
/// </summary>
public sealed class FileScanJob(
    IFileScanRepository scans, IFileStorage storage, IVirusScanner scanner, IBackgroundJobs jobs, TimeProvider timeProvider)
{
    public const string SweepRecurringJobId = "file-scan-sweep";

    /// <summary>The first try plus Hangfire's three retries.</summary>
    public const int MaxAttempts = 4;

    /// <summary>A job holds the scan this long: above the scanner's own 5-minute limit.</summary>
    public static readonly TimeSpan ClaimFor = TimeSpan.FromMinutes(15);

    /// <summary>A queued scan that has not run by then is queued again.</summary>
    public static readonly TimeSpan RequeueAfter = TimeSpan.FromMinutes(30);

    /// <summary>Longer than the gap before Hangfire's last retry (15 minutes), so a due retry is never duplicated.</summary>
    public static readonly TimeSpan RetryWindow = TimeSpan.FromMinutes(25);

    private const int SweepBatch = 500;

    public async Task ScanAsync(string storageKey, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        // Claim first, load second: a second job for the same file (sweep, retry, rescan) stops here.
        if (!await scans.TryClaimAsync(storageKey, now, now + ClaimFor, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var scan = await scans.FindAsync(storageKey, cancellationToken).ConfigureAwait(false);
        if (scan is null || scan.Status != FileScanStatus.Pending)
        {
            return;
        }

        try
        {
            await ScanAndRecordAsync(scan, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Scanner down or too slow, the store failing, the quarantine move or the save failing: count it.
            var failedAt = timeProvider.GetUtcNow();
            scan.RecordError(exception.GetType().Name, failedAt);
            if (scan.Attempts < MaxAttempts)
            {
                await scans.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
                throw;
            }

            // Fail closed: the file stays blocked until an admin scans it again.
            scan.MarkFailed(failedAt);
            await NotifyAdminsAsync(scan, FileScanNotificationTypes.ScanFailed, null, cancellationToken).ConfigureAwait(false);
            await scans.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Every 5 minutes: scans queued long ago that never ran (a lost queue entry, a Worker restart) are queued again.
    /// </summary>
    /// <returns>How many scans were queued.</returns>
    public async Task<int> SweepAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var stale = await scans.TakeStalePendingAsync(now, now - RequeueAfter, now - RetryWindow, SweepBatch, cancellationToken)
            .ConfigureAwait(false);
        foreach (var key in stale)
        {
            jobs.Enqueue<FileScanJob>(job => job.ScanAsync(key, CancellationToken.None));
        }

        return stale.Count;
    }

    /// <summary>Once when the Worker starts: every file the app refers to that has no scan yet gets one (files from before CT-104).</summary>
    public Task<int> BackfillAsync(CancellationToken cancellationToken) => scans.AddMissingAsync(timeProvider.GetUtcNow(), cancellationToken);

    private async Task ScanAndRecordAsync(FileScan scan, CancellationToken cancellationToken)
    {
        var stream = await storage.OpenReadAsync(StorageBucket.Uploads, scan.StorageKey, cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            // A retry after the quarantine move succeeded but the save did not: finish the infected path.
            if (await storage.FindAsync(StorageBucket.Quarantine, scan.StorageKey, cancellationToken).ConfigureAwait(false) is not null)
            {
                await RecordInfectedAsync(scan, scan.VirusName ?? "unknown", cancellationToken).ConfigureAwait(false);
                return;
            }

            // Nothing left to download (the upload was deleted): nothing to alert anyone about either.
            scan.RecordError("NotFound", timeProvider.GetUtcNow());
            scan.MarkFailed(timeProvider.GetUtcNow());
            await scans.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        VirusScanResult result;
        await using (stream.ConfigureAwait(false))
        {
            result = await scanner.ScanAsync(stream, cancellationToken).ConfigureAwait(false);
        }

        if (result.Incomplete)
        {
            // Encrypted or above the scan limits: blocked as not checked (fail closed), never retried.
            var now = timeProvider.GetUtcNow();
            scan.RecordError(result.VirusName ?? "Incomplete", now);
            scan.MarkFailed(now);
            await NotifyAdminsAsync(scan, FileScanNotificationTypes.ScanFailed, null, cancellationToken).ConfigureAwait(false);
            await scans.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (!result.Infected)
        {
            scan.MarkClean(timeProvider.GetUtcNow());
            await scans.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        // Out of the bucket that downloads come from first; the status only says what already happened.
        await storage.MoveAsync(StorageBucket.Uploads, StorageBucket.Quarantine, scan.StorageKey, cancellationToken).ConfigureAwait(false);
        await RecordInfectedAsync(scan, result.VirusName ?? "unknown", cancellationToken).ConfigureAwait(false);
    }

    private async Task RecordInfectedAsync(FileScan scan, string virusName, CancellationToken cancellationToken)
    {
        scan.MarkInfected(virusName, timeProvider.GetUtcNow());
        var community = await scans.FindCommunityNameAsync(scan.CommunityId, cancellationToken).ConfigureAwait(false);
        if (scan.UploaderId != Guid.Empty)
        {
            scans.AddNotification(Alert(scan.UploaderId, FileScanNotificationTypes.Infected, scan, community));
        }

        await NotifyAdminsAsync(scan, FileScanNotificationTypes.InfectedAdmin, community, cancellationToken).ConfigureAwait(false);
        await scans.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private async Task NotifyAdminsAsync(FileScan scan, string type, string? community, CancellationToken cancellationToken)
    {
        community ??= await scans.FindCommunityNameAsync(scan.CommunityId, cancellationToken).ConfigureAwait(false);
        foreach (var admin in await scans.ListSystemAdminsAsync(cancellationToken).ConfigureAwait(false))
        {
            scans.AddNotification(Alert(admin, type, scan, community));
        }
    }

    // Security alerts: high priority, so they are emailed at once and get through mute (TS-11.4).
    private Notification Alert(Guid userId, string type, FileScan scan, string? community) =>
        Notification.Create(
            userId,
            type,
            scan.FileName,
            scan.CommunityId == Guid.Empty ? null : FileScanNotificationTypes.CommunityTarget,
            scan.CommunityId == Guid.Empty ? null : scan.CommunityId,
            timeProvider.GetUtcNow(),
            NotificationPriority.High,
            community);
}

public enum RescanStatus
{
    Ok = 0,
    Forbidden = 1,
    NotFound = 2,
    NotFailed = 3,
}

/// <summary>Scan statuses for the Api (CT-104): what may be downloaded, and the admins' rescan of failed files.</summary>
public sealed class FileScanService(IFileScanRepository scans, IFileScanScheduler scheduler, TimeProvider timeProvider)
{
    /// <summary>Called when an upload is finished: the file is blocked until its scan says clean.</summary>
    public async Task RegisterAsync(string storageKey, Guid communityId, Guid uploaderId, string? fileName, CancellationToken cancellationToken)
    {
        await scans.AddAsync(FileScan.Create(storageKey, communityId, uploaderId, fileName ?? string.Empty, timeProvider.GetUtcNow()), cancellationToken)
            .ConfigureAwait(false);
        scheduler.Scan(storageKey);
    }

    /// <summary>Keys without a scan count as pending: blocked (fail closed) until the sweep scans them.</summary>
    public async Task<FileScanStatuses> StatusesAsync(IEnumerable<string?> storageKeys, CancellationToken cancellationToken)
    {
        var keys = storageKeys.OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        return keys.Count == 0
            ? FileScanStatuses.Empty
            : new FileScanStatuses(await scans.StatusesAsync(keys, cancellationToken).ConfigureAwait(false));
    }

    public const int MaxListed = 200;

    /// <summary>System admins only: the blocked files, to scan failed ones again. Null when not allowed.</summary>
    public async Task<IReadOnlyList<FileScan>?> ListBlockedAsync(CurrentUser user, FileScanStatus status, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.IsSystemAdmin && status is FileScanStatus.Failed or FileScanStatus.Infected or FileScanStatus.Pending
            ? await scans.ListByStatusAsync(status, MaxListed, cancellationToken).ConfigureAwait(false)
            : null;
    }

    public async Task<RescanStatus> RescanAsync(CurrentUser user, string storageKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.IsSystemAdmin)
        {
            return RescanStatus.Forbidden;
        }

        var scan = await scans.FindAsync(storageKey, cancellationToken).ConfigureAwait(false);
        if (scan is null)
        {
            return RescanStatus.NotFound;
        }

        if (!scan.Rescan(timeProvider.GetUtcNow()))
        {
            return RescanStatus.NotFailed;
        }

        await scans.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        scheduler.Scan(storageKey);
        return RescanStatus.Ok;
    }
}

/// <summary>A lookup of scan statuses; a key it does not know is pending.</summary>
public sealed class FileScanStatuses(IReadOnlyDictionary<string, FileScanStatus> statuses)
{
    public static readonly FileScanStatuses Empty = new(new Dictionary<string, FileScanStatus>());

    public FileScanStatus this[string storageKey] => statuses.TryGetValue(storageKey, out var status) ? status : FileScanStatus.Pending;

    public bool IsDownloadable(string? storageKey) => storageKey is not null && this[storageKey] == FileScanStatus.Clean;
}
