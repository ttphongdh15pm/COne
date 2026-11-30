namespace COne.Contracts.Files;

/// <summary>A blocked file, for system admins (CT-104). <see cref="Status"/> is one of <c>FileScanStates</c>.</summary>
public sealed record FileScanResponse(
    string StorageKey,
    string FileName,
    Guid CommunityId,
    Guid UploaderId,
    string Status,
    string? VirusName,
    string? LastError,
    int Attempts,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ScannedAt);

public sealed record RescanFileRequest(string StorageKey);
