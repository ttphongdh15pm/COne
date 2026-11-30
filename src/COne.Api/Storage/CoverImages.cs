using COne.Application.Files;
using COne.Domain.Communities;

namespace COne.Api.Storage;

/// <summary>Community cover images (CT-020): small pictures, shown inline through short-lived URLs.</summary>
public sealed class CoverImages(IFileStorage storage, UploadLimits limits, FileScanService scans)
{
    public static readonly UploadPurpose Purpose =
        new("covers", 5 * UploadLimits.MiB, ["image/png", "image/jpeg", "image/webp", "image/gif"]);

    /// <summary>The virus scan statuses of these communities' covers, in one query (CT-104).</summary>
    public Task<FileScanStatuses> ScansAsync(IEnumerable<Community> communities, CancellationToken cancellationToken) =>
        scans.StatusesAsync(communities.Select(c => c.CoverImageKey), cancellationToken);

    /// <summary>
    /// Everyone who may see the community in a response may see its cover, so the URL is built for every response; but only
    /// once the virus scan says clean (CT-104, TS-16).
    /// </summary>
    public string? UrlFor(Community community, FileScanStatuses statuses)
    {
        ArgumentNullException.ThrowIfNull(community);
        ArgumentNullException.ThrowIfNull(statuses);
        return community.CoverImageKey is { } key && statuses.IsDownloadable(key)
            ? storage.CreateDownloadUrl(StorageBucket.Uploads, key, "cover" + Path.GetExtension(key), inline: true, limits.DownloadUrlLifetime).ToString()
            : null;
    }
}
