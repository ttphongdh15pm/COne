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
            INSERT INTO file_scans (storage_key, community_id, uploader_id, file_name, status, attempts, created_at)
            VALUES ({scan.StorageKey}, {scan.CommunityId}, {scan.UploaderId}, {scan.FileName}, {status}, 0, {scan.CreatedAt})
            ON CONFLICT (storage_key) DO NOTHING
            """,
            cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListStalePendingAsync(DateTimeOffset createdBefore, int take, CancellationToken cancellationToken) =>
        await context.FileScans.AsNoTracking()
            .Where(s => s.Status == FileScanStatus.Pending && s.CreatedAt < createdBefore)
            .OrderBy(s => s.CreatedAt)
            .Select(s => s.StorageKey)
            .Take(take)
            .ToListAsync(cancellationToken);

    // Deleted posts are left out: their files are no longer shown. Covers of communities have no known uploader.
    public Task<int> AddMissingAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO file_scans (storage_key, community_id, uploader_id, file_name, status, attempts, created_at)
            SELECT a.storage_key, p.community_id, p.author_id, a.file_name, 'Pending', 0, {now}
            FROM attachments a JOIN posts p ON p.id = a.post_id
            WHERE p.deleted_at IS NULL
            UNION ALL
            SELECT p.cover_image_key, p.community_id, p.author_id, 'cover', 'Pending', 0, {now}
            FROM posts p
            WHERE p.cover_image_key IS NOT NULL AND p.deleted_at IS NULL
            UNION ALL
            SELECT c.cover_image_key, c.id, '00000000-0000-0000-0000-000000000000', 'cover', 'Pending', 0, {now}
            FROM communities c
            WHERE c.cover_image_key IS NOT NULL
            ON CONFLICT (storage_key) DO NOTHING
            """,
            cancellationToken);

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
