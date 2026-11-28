using COne.Domain.Common;

namespace COne.Domain.Documents;

/// <summary>A file in a community library (FR-30..FR-33).</summary>
public sealed class Document : Entity, ISoftDeletable
{
    public const int MaxNameLength = 255;
    public const int MaxContentTypeLength = 255;
    public const int MaxStorageKeyLength = 512;

    private Document()
    {
    }

    public Guid CommunityId { get; private set; }

    public Guid? FolderId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    public string StorageKey { get; private set; } = string.Empty;

    public ScanStatus ScanStatus { get; private set; }

    public Guid UploadedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Document Create(
        Guid communityId, Guid? folderId, string name, string contentType, long sizeBytes, string storageKey, Guid uploadedBy, DateTimeOffset now) => new()
        {
            CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
            FolderId = folderId is { } f ? Guard.NotEmpty(f, nameof(folderId)) : null,
            Name = Guard.Text(name, MaxNameLength, nameof(name)),
            ContentType = Guard.Text(contentType, MaxContentTypeLength, nameof(contentType)),
            SizeBytes = sizeBytes >= 0 ? sizeBytes : throw new ArgumentOutOfRangeException(nameof(sizeBytes)),
            StorageKey = Guard.Text(storageKey, MaxStorageKeyLength, nameof(storageKey)),
            ScanStatus = ScanStatus.Pending,
            UploadedBy = Guard.NotEmpty(uploadedBy, nameof(uploadedBy)),
            CreatedAt = Guard.Utc(now, nameof(now)),
            UpdatedAt = now,
        };

    public bool CanBeDownloaded => ScanStatus == ScanStatus.Clean && DeletedAt is null;

    public void MarkDeleted(DateTimeOffset deletedAt)
    {
        DeletedAt = Guard.Utc(deletedAt, nameof(deletedAt));
        UpdatedAt = deletedAt;
    }
}
