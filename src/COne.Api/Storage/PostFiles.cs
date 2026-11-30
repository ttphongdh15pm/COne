using COne.Application.Files;
using COne.Application.Posts;
using COne.Contracts.Posts;
using COne.Domain.Posts;

namespace COne.Api.Storage;

/// <summary>Files of announcements (CT-030): attachments and cover images, and how posts are turned into responses.</summary>
public sealed class PostFiles(IFileStorage storage, UploadLimits limits)
{
    public static readonly UploadPurpose Attachments = new("attachments");

    public static readonly UploadPurpose Covers = new("post-covers", 5 * UploadLimits.MiB, ["image/png", "image/jpeg", "image/webp", "image/gif"]);

    /// <param name="row">The post.</param>
    /// <param name="currentUserId">Who asks.</param>
    /// <param name="canEditAny">The user has EditAnyPost in the community.</param>
    /// <param name="confirmedByMe">The user pressed "Read" (FR-23).</param>
    /// <param name="canViewAnyStats">The user has ViewReadStatsAny in the community.</param>
    /// <param name="canModerate">The user has HandleReports: may show a hidden post again (CT-100).</param>
    public PostResponse ToResponse(
        PostRow row, Guid currentUserId, bool canEditAny, bool confirmedByMe = false, bool canViewAnyStats = false, bool canModerate = false)
    {
        ArgumentNullException.ThrowIfNull(row);
        var post = row.Post;
        var scans = row.Scans ?? FileScanStatuses.Empty;
        return new PostResponse(
            post.Id,
            post.CommunityId,
            post.ChannelId,
            post.AuthorId,
            row.Author.DisplayName,
            post.Title,
            post.BodyHtml,
            post.Status.ToString(),
            post.Importance.ToString(),
            post.IsPinned,
            post.CreatedAt,
            post.UpdatedAt,
            post.IsPublished ? post.PublishAt : null,
            post.EditedAt,
            // CT-104: no download link until the virus scan says clean (TS-16).
            post.CoverImageKey is { } cover && scans.IsDownloadable(cover) ? Url(cover, "cover" + Path.GetExtension(cover), inline: true) : null,
            [.. row.Attachments.Select(a => new AttachmentResponse(
                a.Id,
                a.FileName,
                a.ContentType,
                a.SizeBytes,
                scans.IsDownloadable(a.StorageKey) ? Url(a.StorageKey, a.FileName, inline: false) : null,
                scans[a.StorageKey].ToString()))],
            post.AuthorId == currentUserId || (post.IsPublished && canEditAny),
            post.Status == PostStatus.Scheduled ? post.PublishAt : null,
            post.ExpiresAt,
            post.RequiresReadConfirmation,
            confirmedByMe,
            post.IsPublished && (post.AuthorId == currentUserId || canViewAnyStats))
        {
            CoverScanStatus = post.CoverImageKey is { } coverKey ? scans[coverKey].ToString() : null,
            IsHidden = post.IsHidden,
            CanReport = post.IsPublished && post.AuthorId != currentUserId,
            CanUnhide = post.IsHidden && canModerate && post.AuthorId != currentUserId,
        };
    }

    /// <summary>Best effort: a file left behind only wastes space.</summary>
    public async Task<bool> TryDeleteAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await storage.DeleteAsync(StorageBucket.Uploads, key, cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return false;
        }
    }

    private string Url(string key, string fileName, bool inline) =>
        storage.CreateDownloadUrl(StorageBucket.Uploads, key, fileName, inline, limits.DownloadUrlLifetime).ToString();
}
