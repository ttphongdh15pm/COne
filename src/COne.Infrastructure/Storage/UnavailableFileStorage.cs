using COne.Application.Files;

namespace COne.Infrastructure.Storage;

/// <summary>Used when Storage:ServiceUrl is not set (some tests, tools): every file operation explains what is missing.</summary>
internal sealed class UnavailableFileStorage : IFileStorage
{
    private const string Message = "File storage is not configured: set Storage:ServiceUrl (see deploy/compose.yaml).";

    public Task EnsureBucketsAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Uri CreateUploadUrl(StorageBucket bucket, string key, string contentType, TimeSpan validFor) => throw new InvalidOperationException(Message);

    public Task<string> StartMultipartUploadAsync(StorageBucket bucket, string key, string contentType, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);

    public Uri CreatePartUploadUrl(StorageBucket bucket, string key, string uploadId, int partNumber, TimeSpan validFor) =>
        throw new InvalidOperationException(Message);

    public Task CompleteMultipartUploadAsync(
        StorageBucket bucket, string key, string uploadId, IReadOnlyList<UploadedPart> parts, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);

    public Task AbortMultipartUploadAsync(StorageBucket bucket, string key, string uploadId, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);

    public Task<StoredObject?> FindAsync(StorageBucket bucket, string key, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);

    public Uri CreateDownloadUrl(StorageBucket bucket, string key, string fileName, bool inline, TimeSpan validFor) =>
        throw new InvalidOperationException(Message);

    public Task DeleteAsync(StorageBucket bucket, string key, CancellationToken cancellationToken) => throw new InvalidOperationException(Message);

    public Task<Stream?> OpenReadAsync(StorageBucket bucket, string key, CancellationToken cancellationToken) => throw new InvalidOperationException(Message);

    public Task MoveAsync(StorageBucket from, StorageBucket to, string key, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);

    public Task CopyAsync(StorageBucket bucket, string sourceKey, string destinationKey, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);
}
