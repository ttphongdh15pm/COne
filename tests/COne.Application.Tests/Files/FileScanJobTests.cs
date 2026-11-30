using System.Linq.Expressions;
using COne.Application.Authorization;
using COne.Application.Files;
using COne.Application.Jobs;
using COne.Domain.Files;
using COne.Domain.Notifications;

namespace COne.Application.Tests.Files;

public sealed class FileScanJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 3, 0, 0, TimeSpan.Zero);
    private const string Key = "attachments/c/u/0123456789abcdef0123456789abcdef.pdf";

    private readonly FakeScans _scans = new();
    private readonly FakeStorage _storage = new();
    private readonly FakeScanner _scanner = new();
    private readonly FakeJobs _jobs = new();
    private readonly Guid _uploader = Guid.CreateVersion7();
    private readonly Guid _admin = Guid.CreateVersion7();

    public FileScanJobTests()
    {
        _scans.Admins.Add(_admin);
        _scans.Items[Key] = FileScan.Create(Key, Guid.CreateVersion7(), _uploader, "rules.pdf", Now);
        _storage.Uploads[Key] = "hello";
    }

    private FileScanJob Job() => new(_scans, _storage, _scanner, _jobs, new FixedTimeProvider(Now));

    private FileScan Scan => _scans.Items[Key];

    [Fact]
    public async Task ScanAsync_marks_a_clean_file_downloadable_and_tells_nobody()
    {
        await Job().ScanAsync(Key, CancellationToken.None);

        Scan.Status.ShouldBe(FileScanStatus.Clean);
        _storage.Uploads.ShouldContainKey(Key);
        _scans.Notifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task ScanAsync_quarantines_an_infected_file_and_tells_the_uploader_and_the_admins()
    {
        _scanner.Result = new VirusScanResult(true, "Eicar-Test-Signature");

        await Job().ScanAsync(Key, CancellationToken.None);

        Scan.Status.ShouldBe(FileScanStatus.Infected);
        Scan.VirusName.ShouldBe("Eicar-Test-Signature");
        _storage.Uploads.ShouldNotContainKey(Key);
        _storage.Quarantine.ShouldContainKey(Key);
        _scans.Notifications.ShouldContain(n => n.UserId == _uploader && n.Type == FileScanNotificationTypes.Infected);
        _scans.Notifications.ShouldContain(n => n.UserId == _admin && n.Type == FileScanNotificationTypes.InfectedAdmin);
        _scans.Notifications.ShouldAllBe(n => n.Priority == NotificationPriority.High && n.Title == "rules.pdf" && n.Context == "HR");
    }

    [Fact]
    public async Task ScanAsync_throws_while_attempts_remain_so_hangfire_retries()
    {
        _scanner.Fail = true;

        await Should.ThrowAsync<IOException>(() => Job().ScanAsync(Key, CancellationToken.None));

        Scan.Status.ShouldBe(FileScanStatus.Pending);
        Scan.LastError.ShouldBe(nameof(IOException));
        _scans.Notifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task ScanAsync_blocks_the_file_for_good_after_the_last_attempt_and_tells_the_admins()
    {
        _scanner.Fail = true;
        for (var i = 1; i < FileScanJob.MaxAttempts; i++)
        {
            await Should.ThrowAsync<IOException>(() => Job().ScanAsync(Key, CancellationToken.None));
        }

        await Job().ScanAsync(Key, CancellationToken.None);

        Scan.Status.ShouldBe(FileScanStatus.Failed);
        _storage.Uploads.ShouldContainKey(Key);
        _scans.Notifications.ShouldHaveSingleItem().Type.ShouldBe(FileScanNotificationTypes.ScanFailed);
    }

    [Fact]
    public async Task ScanAsync_of_a_deleted_upload_fails_quietly()
    {
        _storage.Uploads.Clear();

        await Job().ScanAsync(Key, CancellationToken.None);

        Scan.Status.ShouldBe(FileScanStatus.Failed);
        _scans.Notifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task ScanAsync_does_nothing_for_a_file_already_scanned()
    {
        Scan.MarkClean(Now);
        _scanner.Result = new VirusScanResult(true, "Late");

        await Job().ScanAsync(Key, CancellationToken.None);

        Scan.Status.ShouldBe(FileScanStatus.Clean);
        _scanner.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task SweepAsync_queues_stale_scans()
    {
        _scans.Stale.Add(Key);

        var queued = await Job().SweepAsync(CancellationToken.None);

        queued.ShouldBe(1);
        _jobs.Queued.ShouldHaveSingleItem().ShouldContain(nameof(FileScanJob.ScanAsync));
    }

    [Fact]
    public async Task BackfillAsync_gives_older_files_a_scan()
    {
        await Job().BackfillAsync(CancellationToken.None);

        _scans.MissingAdded.ShouldBeTrue();
    }

    [Fact]
    public async Task ScanAsync_does_nothing_while_another_job_holds_the_scan()
    {
        _scans.HeldElsewhere.Add(Key);

        await Job().ScanAsync(Key, CancellationToken.None);

        _scanner.Calls.ShouldBe(0);
        Scan.Status.ShouldBe(FileScanStatus.Pending);
    }

    [Fact]
    public async Task A_scanner_timeout_counts_as_a_failed_attempt()
    {
        _scanner.TimeOut = true;

        await Should.ThrowAsync<TaskCanceledException>(() => Job().ScanAsync(Key, CancellationToken.None));

        Scan.Attempts.ShouldBe(1);
        Scan.LastError.ShouldBe(nameof(TaskCanceledException));
    }

    [Fact]
    public async Task An_encrypted_or_too_large_archive_is_blocked_at_once_and_reported_to_the_admins()
    {
        // The user's decision: what cannot be fully checked is blocked (fail closed).
        _scanner.Result = new VirusScanResult(false, "Heuristics.Encrypted.Zip", Incomplete: true);

        await Job().ScanAsync(Key, CancellationToken.None);

        Scan.Status.ShouldBe(FileScanStatus.Failed);
        Scan.LastError.ShouldBe("Heuristics.Encrypted.Zip");
        _storage.Uploads.ShouldContainKey(Key);
        _scans.Notifications.ShouldHaveSingleItem().Type.ShouldBe(FileScanNotificationTypes.ScanFailed);
    }

    [Fact]
    public async Task A_failed_quarantine_move_is_retried_and_the_file_stays_blocked()
    {
        _scanner.Result = new VirusScanResult(true, "Eicar-Test-Signature");
        _storage.FailMove = true;

        await Should.ThrowAsync<IOException>(() => Job().ScanAsync(Key, CancellationToken.None));

        Scan.Status.ShouldBe(FileScanStatus.Pending);
        Scan.Attempts.ShouldBe(1);
        _scans.Notifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_retry_after_the_file_was_already_quarantined_still_reports_it()
    {
        // The move worked but the save did not: the next attempt finds the file in quarantine.
        _storage.Quarantine[Key] = _storage.Uploads[Key];
        _storage.Uploads.Clear();

        await Job().ScanAsync(Key, CancellationToken.None);

        Scan.Status.ShouldBe(FileScanStatus.Infected);
        _scans.Notifications.ShouldContain(n => n.Type == FileScanNotificationTypes.Infected);
        _scans.Notifications.ShouldContain(n => n.Type == FileScanNotificationTypes.InfectedAdmin);
    }

    [Fact]
    public async Task Statuses_treat_unknown_files_as_pending()
    {
        var service = new FileScanService(_scans, new NullFileScanScheduler(), new FixedTimeProvider(Now));
        Scan.MarkClean(Now);

        var statuses = await service.StatusesAsync([Key, "covers/never-registered.png", null], CancellationToken.None);

        statuses.IsDownloadable(Key).ShouldBeTrue();
        statuses["covers/never-registered.png"].ShouldBe(FileScanStatus.Pending);
        statuses.IsDownloadable(null).ShouldBeFalse();
    }

    [Fact]
    public async Task RescanAsync_is_for_system_admins_and_failed_files_only()
    {
        var service = new FileScanService(_scans, new NullFileScanScheduler(), new FixedTimeProvider(Now));
        Scan.RecordError("SocketException", Now);
        Scan.MarkFailed(Now);

        (await service.RescanAsync(new CurrentUser(_uploader, IsSystemAdmin: false), Key, CancellationToken.None)).ShouldBe(RescanStatus.Forbidden);
        (await service.RescanAsync(new CurrentUser(_admin, IsSystemAdmin: true), "nope", CancellationToken.None)).ShouldBe(RescanStatus.NotFound);
        (await service.RescanAsync(new CurrentUser(_admin, IsSystemAdmin: true), Key, CancellationToken.None)).ShouldBe(RescanStatus.Ok);
        Scan.Status.ShouldBe(FileScanStatus.Pending);
        (await service.RescanAsync(new CurrentUser(_admin, IsSystemAdmin: true), Key, CancellationToken.None)).ShouldBe(RescanStatus.NotFailed);
    }

    private sealed class FakeScanner : IVirusScanner
    {
        public VirusScanResult Result { get; set; } = VirusScanResult.Clean;

        public bool Fail { get; set; }

        public bool TimeOut { get; set; }

        public int Calls { get; private set; }

        public Task<VirusScanResult> ScanAsync(Stream content, CancellationToken cancellationToken)
        {
            Calls++;
            if (TimeOut)
            {
                // What a socket timeout looks like when the job itself is not being stopped.
                throw new TaskCanceledException("timed out");
            }

            return Fail ? throw new IOException("clamd is down") : Task.FromResult(Result);
        }
    }

    private sealed class FakeStorage : IFileStorage
    {
        public Dictionary<string, string> Uploads { get; } = [];

        public Dictionary<string, string> Quarantine { get; } = [];

        public Task<StoredObject?> FindAsync(StorageBucket bucket, string key, CancellationToken cancellationToken) =>
            Task.FromResult(bucket == StorageBucket.Quarantine && Quarantine.ContainsKey(key) ? new StoredObject(key, 1, "text/plain") : null);

        public Task<Stream?> OpenReadAsync(StorageBucket bucket, string key, CancellationToken cancellationToken) =>
            Task.FromResult<Stream?>(Uploads.TryGetValue(key, out var text) ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(text)) : null);

        public Task MoveAsync(StorageBucket from, StorageBucket to, string key, CancellationToken cancellationToken)
        {
            if (FailMove)
            {
                throw new IOException("store is down");
            }

            Quarantine[key] = Uploads[key];
            Uploads.Remove(key);
            return Task.CompletedTask;
        }

        public bool FailMove { get; set; }

        public Task CopyAsync(StorageBucket bucket, string sourceKey, string destinationKey, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task EnsureBucketsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Uri CreateUploadUrl(StorageBucket bucket, string key, string contentType, TimeSpan validFor) => throw new NotSupportedException();

        public Task<string> StartMultipartUploadAsync(StorageBucket bucket, string key, string contentType, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Uri CreatePartUploadUrl(StorageBucket bucket, string key, string uploadId, int partNumber, TimeSpan validFor) =>
            throw new NotSupportedException();

        public Task CompleteMultipartUploadAsync(
            StorageBucket bucket, string key, string uploadId, IReadOnlyList<UploadedPart> parts, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AbortMultipartUploadAsync(StorageBucket bucket, string key, string uploadId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();


        public Uri CreateDownloadUrl(StorageBucket bucket, string key, string fileName, bool inline, TimeSpan validFor) =>
            throw new NotSupportedException();

        public Task DeleteAsync(StorageBucket bucket, string key, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class FakeJobs : IBackgroundJobs
    {
        public List<string> Queued { get; } = [];

        public string Enqueue<TJob>(Expression<Func<TJob, Task>> job)
        {
            Queued.Add(job.ToString());
            return Guid.NewGuid().ToString();
        }

        public string Schedule<TJob>(Expression<Func<TJob, Task>> job, DateTimeOffset at) => Enqueue(job);

        public bool Cancel(string jobId) => true;
    }

    private sealed class FakeScans : IFileScanRepository
    {
        public Dictionary<string, FileScan> Items { get; } = [];

        public List<Guid> Admins { get; } = [];

        public List<string> Stale { get; } = [];

        public List<Notification> Notifications { get; } = [];

        public bool MissingAdded { get; private set; }

        public Task<FileScan?> FindAsync(string storageKey, CancellationToken cancellationToken) => Task.FromResult(Items.GetValueOrDefault(storageKey));

        public Task<IReadOnlyDictionary<string, FileScanStatus>> StatusesAsync(IReadOnlyCollection<string> storageKeys, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, FileScanStatus>>(
                Items.Where(i => storageKeys.Contains(i.Key)).ToDictionary(i => i.Key, i => i.Value.Status));

        public Task AddAsync(FileScan scan, CancellationToken cancellationToken)
        {
            Items.TryAdd(scan.StorageKey, scan);
            return Task.CompletedTask;
        }

        public HashSet<string> HeldElsewhere { get; } = [];

        public Task<bool> TryClaimAsync(string storageKey, DateTimeOffset now, DateTimeOffset claimUntil, CancellationToken cancellationToken) =>
            Task.FromResult(!HeldElsewhere.Contains(storageKey) && Items.TryGetValue(storageKey, out var scan) && scan.Status == FileScanStatus.Pending);

        public Task<IReadOnlyList<string>> TakeStalePendingAsync(
            DateTimeOffset now, DateTimeOffset queuedBefore, DateTimeOffset lastAttemptBefore, int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>>(Stale);

        public Task<int> AddMissingAsync(DateTimeOffset now, CancellationToken cancellationToken)
        {
            MissingAdded = true;
            return Task.FromResult(0);
        }

        public Task<IReadOnlyList<FileScan>> ListByStatusAsync(FileScanStatus status, int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<FileScan>>([.. Items.Values.Where(s => s.Status == status)]);

        public Task<IReadOnlyList<Guid>> ListSystemAdminsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Guid>>(Admins);

        public Task<string?> FindCommunityNameAsync(Guid communityId, CancellationToken cancellationToken) => Task.FromResult<string?>("HR");

        public void AddNotification(Notification notification) => Notifications.Add(notification);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
