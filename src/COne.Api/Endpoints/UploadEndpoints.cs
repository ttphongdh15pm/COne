using COne.Api.Authorization;
using COne.Application.Files;
using COne.Contracts.Files;
using COne.Domain.Communities;

namespace COne.Api.Endpoints;

/// <summary>
/// Shared direct-to-storage upload routes (CT-005, TS-9). Each feature maps them under its own path with its own
/// permission, e.g. a community cover image needs EditCommunity, documents need UploadDocuments.
/// </summary>
public static class UploadEndpoints
{
    public delegate Task<IResult> UploadCompleted(Guid communityId, StoredObject stored, string? fileName, HttpContext http, CancellationToken cancellationToken);

    /// <param name="group">A group whose route has {communityId:guid}.</param>
    /// <param name="purpose">What is uploaded; decides the key prefix, size cap and content types.</param>
    /// <param name="permission">Community permission needed to upload.</param>
    /// <param name="completed">What the feature does with the finished file (e.g. set it as the cover image).</param>
    public static RouteGroupBuilder MapUploadRoutes(
        this RouteGroupBuilder group, UploadPurpose purpose, CommunityPermission permission, UploadCompleted completed)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(purpose);
        ArgumentNullException.ThrowIfNull(completed);

        group.MapPost("/uploads", async (Guid communityId, StartUploadRequest request, UploadService uploads, HttpContext http, CancellationToken ct) =>
            {
                var result = await uploads.StartAsync(
                    purpose, communityId, http.GetCurrentUser().UserId, request.FileName, request.ContentType, request.SizeBytes, ct);
                return result is { Status: UploadStatus.Ok, Ticket: { } ticket } ? Results.Ok(ToResponse(ticket)) : ToProblem(result.Status);
            })
            .RequireCommunityPermission(permission);

        group.MapPost(
                "/uploads/complete",
                async (Guid communityId, CompleteUploadRequest request, UploadService uploads, FileScanService scans, HttpContext http, CancellationToken ct) =>
            {
                var userId = http.GetCurrentUser().UserId;
                var parts = request.Parts?.Select(p => new UploadedPart(p.PartNumber, p.ETag)).ToList();
                var result = await uploads.CompleteAsync(purpose, communityId, userId, request.Key, request.UploadId, parts, ct);
                if (result is not { Status: UploadStatus.Ok, Object: { } stored })
                {
                    return ToProblem(result.Status);
                }

                // CT-104: every finished upload is blocked until its virus scan says clean.
                await scans.RegisterAsync(stored.Key, communityId, userId, request.FileName, ct);
                return await completed(communityId, stored, request.FileName, http, ct);
            })
            .RequireCommunityPermission(permission);

        group.MapPost("/uploads/abort", async (Guid communityId, AbortUploadRequest request, UploadService uploads, HttpContext http, CancellationToken ct) =>
                await uploads.AbortAsync(purpose, communityId, http.GetCurrentUser().UserId, request.Key, request.UploadId, ct) == UploadStatus.Ok
                    ? Results.NoContent()
                    : Results.NotFound())
            .RequireCommunityPermission(permission);

        return group;
    }

    private static UploadTicketResponse ToResponse(UploadTicket ticket) =>
        new(ticket.Key, ticket.ContentType, ticket.Url, ticket.UploadId, ticket.PartSizeBytes,
            [.. ticket.Parts.Select(p => new UploadPartResponse(p.PartNumber, p.Url))], ticket.ExpiresAt);

    private static IResult ToProblem(UploadStatus status) => status switch
    {
        UploadStatus.TooLarge => Results.Problem(
            title: "The file is too large.", statusCode: StatusCodes.Status413PayloadTooLarge, type: "https://cone/errors/file-too-large"),
        UploadStatus.TypeNotAllowed => Results.Problem(
            title: "This type of file is not allowed here.", statusCode: StatusCodes.Status415UnsupportedMediaType, type: "https://cone/errors/file-type"),
        UploadStatus.NotFound => Results.NotFound(),
        _ => Results.Problem(title: "Give a file name, a content type and a size above zero.", statusCode: StatusCodes.Status400BadRequest),
    };
}
