using System.Text.RegularExpressions;

namespace COne.Application.Files;

public enum UploadStatus
{
    Ok = 0,
    TooLarge = 1,
    TypeNotAllowed = 2,
    Invalid = 3,
    NotFound = 4,
}

public sealed record UploadPartTicket(int PartNumber, Uri Url);

/// <summary>
/// How the client uploads: one PUT to <see cref="Url"/>, or (multipart) one PUT per part and then complete.
/// </summary>
public sealed record UploadTicket(
    string Key,
    string ContentType,
    Uri? Url,
    string? UploadId,
    long PartSizeBytes,
    IReadOnlyList<UploadPartTicket> Parts,
    DateTimeOffset ExpiresAt);

public sealed record StartUploadResult(UploadStatus Status, UploadTicket? Ticket = null);

public sealed record CompleteUploadResult(UploadStatus Status, StoredObject? Object = null);

/// <summary>
/// Direct-to-storage uploads (CT-005, TS-9). Keys are "{purpose}/{community}/{user}/{random}{.ext}", so completing
/// or aborting checks that the key belongs to the same community and user without keeping server-side state.
/// Callers check the community permission first.
/// </summary>
public sealed partial class UploadService(IFileStorage storage, UploadLimits limits, TimeProvider timeProvider)
{
    public const int MaxFileNameLength = 255;
    public const int MaxParts = 10_000;

    public async Task<StartUploadResult> StartAsync(
        UploadPurpose purpose, Guid communityId, Guid userId, string fileName, string contentType, long sizeBytes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > MaxFileNameLength || string.IsNullOrWhiteSpace(contentType) || sizeBytes <= 0)
        {
            return new StartUploadResult(UploadStatus.Invalid);
        }

        var check = Check(purpose, fileName, contentType, sizeBytes);
        if (check != UploadStatus.Ok)
        {
            return new StartUploadResult(check);
        }

        var key = $"{Prefix(purpose, communityId, userId)}{Guid.CreateVersion7():N}{Extension(fileName)}";
        var type = contentType.Trim().ToLowerInvariant();
        var expiresAt = timeProvider.GetUtcNow().Add(limits.UploadUrlLifetime);

        if (sizeBytes <= limits.MultipartThresholdBytes)
        {
            var url = storage.CreateUploadUrl(StorageBucket.Uploads, key, type, limits.UploadUrlLifetime);
            return new StartUploadResult(UploadStatus.Ok, new UploadTicket(key, type, url, null, sizeBytes, [], expiresAt));
        }

        var partCount = (int)Math.Ceiling(sizeBytes / (double)limits.PartSizeBytes);
        if (partCount > MaxParts)
        {
            return new StartUploadResult(UploadStatus.TooLarge);
        }

        var uploadId = await storage.StartMultipartUploadAsync(StorageBucket.Uploads, key, type, cancellationToken).ConfigureAwait(false);
        var parts = Enumerable.Range(1, partCount)
            .Select(n => new UploadPartTicket(n, storage.CreatePartUploadUrl(StorageBucket.Uploads, key, uploadId, n, limits.UploadUrlLifetime)))
            .ToList();
        return new StartUploadResult(UploadStatus.Ok, new UploadTicket(key, type, null, uploadId, limits.PartSizeBytes, parts, expiresAt));
    }

    /// <summary>
    /// Finishes a multipart upload (when <paramref name="uploadId"/> is given) and checks the stored object against the
    /// limits again: a pre-signed PUT cannot enforce the size, so an oversized or wrongly typed file is deleted here.
    /// </summary>
    public async Task<CompleteUploadResult> CompleteAsync(
        UploadPurpose purpose, Guid communityId, Guid userId, string key, string? uploadId, IReadOnlyList<UploadedPart>? parts,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        if (!Owns(purpose, communityId, userId, key))
        {
            return new CompleteUploadResult(UploadStatus.NotFound);
        }

        if (!string.IsNullOrEmpty(uploadId))
        {
            if (parts is not { Count: > 0 } || parts.Count > MaxParts || parts.Any(p => p.PartNumber < 1 || string.IsNullOrWhiteSpace(p.ETag)))
            {
                return new CompleteUploadResult(UploadStatus.Invalid);
            }

            await storage.CompleteMultipartUploadAsync(StorageBucket.Uploads, key, uploadId, [.. parts.OrderBy(p => p.PartNumber)], cancellationToken)
                .ConfigureAwait(false);
        }

        var stored = await storage.FindAsync(StorageBucket.Uploads, key, cancellationToken).ConfigureAwait(false);
        if (stored is null)
        {
            return new CompleteUploadResult(UploadStatus.NotFound);
        }

        var check = Check(purpose, key, stored.ContentType, stored.SizeBytes);
        if (check != UploadStatus.Ok)
        {
            await storage.DeleteAsync(StorageBucket.Uploads, key, cancellationToken).ConfigureAwait(false);
            return new CompleteUploadResult(check);
        }

        // CT-104: the upload URL stays valid for a while, so the uploader could replace the object after its clean scan.
        // The finished file is copied to a new key that no upload URL can write to; that key is what gets scanned and served.
        var sealedKey = $"{Prefix(purpose, communityId, userId)}{Guid.CreateVersion7():N}{Extension(key)}";
        await storage.CopyAsync(StorageBucket.Uploads, key, sealedKey, cancellationToken).ConfigureAwait(false);
        await storage.DeleteAsync(StorageBucket.Uploads, key, cancellationToken).ConfigureAwait(false);
        return new CompleteUploadResult(UploadStatus.Ok, stored with { Key = sealedKey });
    }

    public async Task<UploadStatus> AbortAsync(
        UploadPurpose purpose, Guid communityId, Guid userId, string key, string uploadId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        if (!Owns(purpose, communityId, userId, key) || string.IsNullOrWhiteSpace(uploadId))
        {
            return UploadStatus.NotFound;
        }

        await storage.AbortMultipartUploadAsync(StorageBucket.Uploads, key, uploadId, cancellationToken).ConfigureAwait(false);
        return UploadStatus.Ok;
    }

    /// <summary>True when the key was issued by <see cref="StartAsync"/> for this purpose, community and user.</summary>
    public static bool Owns(UploadPurpose purpose, Guid communityId, Guid userId, string? key)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        return key is not null
               && key.StartsWith(Prefix(purpose, communityId, userId), StringComparison.Ordinal)
               && KeyTail().IsMatch(key[Prefix(purpose, communityId, userId).Length..]);
    }

    /// <summary>The key belongs to this community, whoever uploaded it (for files the community already uses).</summary>
    public static bool BelongsToCommunity(UploadPurpose purpose, Guid communityId, string? key)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        return key is not null && key.StartsWith($"{purpose.Name}/{communityId:N}/", StringComparison.Ordinal);
    }

    private UploadStatus Check(UploadPurpose purpose, string fileName, string contentType, long sizeBytes)
    {
        var max = Math.Min(purpose.MaxFileSizeBytes ?? long.MaxValue, limits.MaxFileSizeBytes);
        if (sizeBytes > max)
        {
            return UploadStatus.TooLarge;
        }

        var type = contentType.Split(';')[0].Trim().ToLowerInvariant();
        if (limits.BlockedExtensions.Contains(Extension(fileName))
            || (purpose.AllowedContentTypes is { } allowed && !allowed.Contains(type)))
        {
            return UploadStatus.TypeNotAllowed;
        }

        return UploadStatus.Ok;
    }

    private static string Prefix(UploadPurpose purpose, Guid communityId, Guid userId) => $"{purpose.Name}/{communityId:N}/{userId:N}/";

    // Only a safe, short extension goes into the key; the original file name is kept by the caller.
    private static string Extension(string fileName)
    {
        var extension = Path.GetExtension(fileName.Trim()).ToLowerInvariant();
        return SafeExtension().IsMatch(extension) ? extension : string.Empty;
    }

    [GeneratedRegex("^\\.[a-z0-9]{1,10}$")]
    private static partial Regex SafeExtension();

    [GeneratedRegex("^[0-9a-f]{32}(\\.[a-z0-9]{1,10})?$")]
    private static partial Regex KeyTail();
}
