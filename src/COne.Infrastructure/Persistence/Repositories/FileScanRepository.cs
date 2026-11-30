using COne.Application.Files;
using COne.Domain.Files;
using COne.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class FileScanRepository(AppDbContext context) : IFileScanRepository
{
    public Task<FileScan?> FindAsync(string storageKey, CancellationToken cancellationToken) =>
        context.FileScans.FirstOrDefaultAsync(s => s.StorageKey == storageKey, cancellationToken);

    public async Task<IReadOnlyDictionary<string, FileScanStatus>> StatusesAsync(
        IReadOnlyCollection<string> storageKeys, CancellationToken cancellationToken) =>
        await context.FileScans.AsNoTracking()
            .Where(s => storageKeys.Contains(s.StorageKey))
            .ToDictionaryAsync(s => s.StorageKey, s => s.Status, StringComparer.Ordinal, cancellationToken);

    public Task AddAsync(FileScan scan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scan);
        var status = scan.Status.ToString();
        return context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO file_scans (storage_key, community_id, uploader_id, file_name, status, attempts, created_at, queued_at)
            VALUES ({scan.StorageKey}, {scan.CommunityId}, {scan.UploaderId}, {scan.FileName}, {status}, 0, {scan.CreatedAt}, {scan.QueuedAt})
            ON CONFLICT (storage_key) DO NOTHING
            """,
            cancellationToken);
    }

    public async Task<bool> TryClaimAsync(string storageKey, DateTimeOffset now, DateTimeOffset claimUntil, CancellationToken cancellationToken) =>
        await context.FileScans
            .Where(s => s.StorageKey == storageKey && s.Status == FileScanStatus.Pending && (s.ClaimedUntil == null || s.ClaimedUntil < now))
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.ClaimedUntil, claimUntil), cancellationToken)
        == 1;

    public async Task<IReadOnlyList<string>> TakeStalePendingAsync(
        DateTimeOffset now, DateTimeOffset queuedBefore, DateTimeOffset lastAttemptBefore, int take, CancellationToken cancellationToken)
    {
        var keys = await context.FileScans.AsNoTracking()
            .Where(s => s.Status == FileScanStatus.Pending
                && (s.ClaimedUntil == null || s.ClaimedUntil < now)
                && s.QueuedAt < queuedBefore
                && (s.LastAttemptAt == null || s.LastAttemptAt < lastAttemptBefore))
            .OrderBy(s => s.QueuedAt)
            .Select(s => s.StorageKey)
            .Take(take)
            .ToListAsync(cancellationToken);
        if (keys.Count > 0)
        {
            await context.FileScans.Where(s => keys.Contains(s.StorageKey))
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.QueuedAt, now), cancellationToken);
        }

        return keys;
    }

    // Deleted posts are left out: their files are no longer shown. A cover's uploader is the user id in its key
    // ("covers/{community}/{user}/..."). queued_at is far in the past, so the next sweep queues them, 500 at a time.
    public Task<int> AddMissingAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var longAgo = DateTimeOffset.UnixEpoch;
        return context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO file_scans (storage_key, community_id, uploader_id, file_name, status, attempts, created_at, queued_at)
            SELECT a.storage_key, p.community_id, p.author_id, a.file_name, 'Pending', 0, {now}, {longAgo}
            FROM attachments a JOIN posts p ON p.id = a.post_id
            WHERE p.deleted_at IS NULL
            UNION ALL
            SELECT p.cover_image_key, p.community_id, p.author_id, 'cover', 'Pending', 0, {now}, {longAgo}
            FROM posts p
            WHERE p.cover_image_key IS NOT NULL AND p.deleted_at IS NULL
            UNION ALL
            SELECT c.cover_image_key, c.id,
                   CASE WHEN split_part(c.cover_image_key, '/', 3) ~ '^[0-9a-f]+$' AND length(split_part(c.cover_image_key, '/', 3)) = 32
                        THEN split_part(c.cover_image_key, '/', 3)::uuid
                        ELSE '00000000-0000-0000-0000-000000000000'::uuid END,
                   'cover', 'Pending', 0, {now}, {longAgo}
            FROM communities c
            WHERE c.cover_image_key IS NOT NULL
            ON CONFLICT (storage_key) DO NOTHING
            """,
            cancellationToken);
    }

    public async Task<IReadOnlyList<FileScan>> ListByStatusAsync(FileScanStatus status, int take, CancellationToken cancellationToken) =>
        await context.FileScans.AsNoTracking()
            .Where(s => s.Status == status)
            .OrderByDescending(s => s.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListSystemAdminsAsync(CancellationToken cancellationToken) =>
        await context.Users.AsNoTracking().Where(u => u.IsSystemAdmin && u.IsActive).Select(u => u.Id).ToListAsync(cancellationToken);

    public Task<string?> FindCommunityNameAsync(Guid communityId, CancellationToken cancellationToken) =>
        context.Communities.AsNoTracking().Where(c => c.Id == communityId).Select(c => c.Name).FirstOrDefaultAsync(cancellationToken);

    public void AddNotification(Notification notification) => context.Notifications.Add(notification);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
