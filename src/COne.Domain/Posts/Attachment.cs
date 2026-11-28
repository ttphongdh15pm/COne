using COne.Domain.Common;

namespace COne.Domain.Posts;

/// <summary>A file attached to a post (FR-20). The bytes live in S3 storage under StorageKey.</summary>
public sealed class Attachment : Entity
{
    public const int MaxFileNameLength = 255;
    public const int MaxContentTypeLength = 255;
    public const int MaxStorageKeyLength = 512;

    private Attachment()
    {
    }

    public Guid PostId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    public string StorageKey { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static Attachment Create(Guid postId, string fileName, string contentType, long sizeBytes, string storageKey, DateTimeOffset now) => new()
    {
        PostId = Guard.NotEmpty(postId, nameof(postId)),
        FileName = Guard.Text(fileName, MaxFileNameLength, nameof(fileName)),
        ContentType = Guard.Text(contentType, MaxContentTypeLength, nameof(contentType)),
        SizeBytes = sizeBytes >= 0 ? sizeBytes : throw new ArgumentOutOfRangeException(nameof(sizeBytes)),
        StorageKey = Guard.Text(storageKey, MaxStorageKeyLength, nameof(storageKey)),
        CreatedAt = Guard.Utc(now, nameof(now)),
    };
}
