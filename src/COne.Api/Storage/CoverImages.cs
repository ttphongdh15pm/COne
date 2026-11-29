using COne.Application.Files;
using COne.Domain.Communities;

namespace COne.Api.Storage;

/// <summary>Community cover images (CT-020): small pictures, shown inline through short-lived URLs.</summary>
public sealed class CoverImages(IFileStorage storage, UploadLimits limits)
{
    public static readonly UploadPurpose Purpose =
        new("covers", 5 * UploadLimits.MiB, ["image/png", "image/jpeg", "image/webp", "image/gif"]);

    /// <summary>Everyone who may see the community in a response may see its cover, so the URL is built for every response.</summary>
    public string? UrlFor(Community community)
    {
        ArgumentNullException.ThrowIfNull(community);
        return community.CoverImageKey is { } key
            ? storage.CreateDownloadUrl(StorageBucket.Uploads, key, "cover" + Path.GetExtension(key), inline: true, limits.DownloadUrlLifetime).ToString()
            : null;
    }
}
