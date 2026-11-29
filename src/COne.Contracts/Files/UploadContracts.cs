namespace COne.Contracts.Files;

public sealed record StartUploadRequest(string FileName, string ContentType, long SizeBytes);

public sealed record UploadPartResponse(int PartNumber, Uri Url);

/// <summary>
/// Single upload: PUT the file to <see cref="Url"/> with the given Content-Type. Multipart: PUT each slice of
/// <see cref="PartSizeBytes"/> to its part URL, keep each response's ETag header, then complete with them.
/// </summary>
public sealed record UploadTicketResponse(
    string Key,
    string ContentType,
    Uri? Url,
    string? UploadId,
    long PartSizeBytes,
    IReadOnlyList<UploadPartResponse> Parts,
    DateTimeOffset ExpiresAt);

public sealed record UploadedPartRequest(int PartNumber, string ETag);

public sealed record CompleteUploadRequest(string Key, string? UploadId, IReadOnlyList<UploadedPartRequest>? Parts);

public sealed record AbortUploadRequest(string Key, string UploadId);
