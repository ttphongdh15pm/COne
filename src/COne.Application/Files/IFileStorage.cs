namespace COne.Application.Files;

/// <summary>Where an object lives. Bucket names come from configuration (TS-9).</summary>
public enum StorageBucket
{
    /// <summary>Original files as uploaded.</summary>
    Uploads = 0,

    /// <summary>Generated previews (Gotenberg, later).</summary>
    Previews = 1,

    /// <summary>Files blocked by the virus scan; never handed out.</summary>
    Quarantine = 2,
}

public sealed record StoredObject(string Key, long SizeBytes, string ContentType);

public sealed record UploadedPart(int PartNumber, string ETag);

/// <summary>
/// Port for S3-compatible object storage (CT-005, ADR-0003). Only the S3 protocol is used, so SeaweedFS can be
/// swapped for Garage or another internal S3 store by configuration alone. Pre-signed URLs let clients upload
/// and download directly, without the bytes passing through the Api.
/// </summary>
public interface IFileStorage
{
    Task EnsureBucketsAsync(CancellationToken cancellationToken);

    /// <summary>A URL the client PUTs the whole file to, with exactly this Content-Type header.</summary>
    Uri CreateUploadUrl(StorageBucket bucket, string key, string contentType, TimeSpan validFor);

    /// <summary>Starts a multipart upload for large files; returns the upload id.</summary>
    Task<string> StartMultipartUploadAsync(StorageBucket bucket, string key, string contentType, CancellationToken cancellationToken);

    /// <summary>A URL the client PUTs one part to; the response's ETag header is needed to complete the upload.</summary>
    Uri CreatePartUploadUrl(StorageBucket bucket, string key, string uploadId, int partNumber, TimeSpan validFor);

    Task CompleteMultipartUploadAsync(
        StorageBucket bucket, string key, string uploadId, IReadOnlyList<UploadedPart> parts, CancellationToken cancellationToken);

    Task AbortMultipartUploadAsync(StorageBucket bucket, string key, string uploadId, CancellationToken cancellationToken);

    /// <summary>Size and type of a stored object, or null when it does not exist.</summary>
    Task<StoredObject?> FindAsync(StorageBucket bucket, string key, CancellationToken cancellationToken);

    /// <summary>
    /// A short-lived download URL. Call it only after checking the user may see the file.
    /// <paramref name="inline"/> shows the file in the browser (images); otherwise it downloads as <paramref name="fileName"/>.
    /// </summary>
    Uri CreateDownloadUrl(StorageBucket bucket, string key, string fileName, bool inline, TimeSpan validFor);

    Task DeleteAsync(StorageBucket bucket, string key, CancellationToken cancellationToken);

    /// <summary>Reads the object, for the virus scan (CT-104); null when it does not exist. The caller disposes the stream.</summary>
    Task<Stream?> OpenReadAsync(StorageBucket bucket, string key, CancellationToken cancellationToken);

    /// <summary>Copies the object to <paramref name="to"/> under the same key, then deletes it from <paramref name="from"/>.</summary>
    Task MoveAsync(StorageBucket from, StorageBucket to, string key, CancellationToken cancellationToken);

    /// <summary>Server-side copy inside one bucket; nothing passes through the Api.</summary>
    Task CopyAsync(StorageBucket bucket, string sourceKey, string destinationKey, CancellationToken cancellationToken);
}
