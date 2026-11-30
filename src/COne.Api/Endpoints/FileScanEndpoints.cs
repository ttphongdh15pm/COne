using COne.Api.Authorization;
using COne.Application.Files;
using COne.Contracts.Files;
using COne.Domain.Files;

namespace COne.Api.Endpoints;

/// <summary>
/// Virus scan administration (CT-104), for system admins: list blocked files and scan a failed one again. An infected
/// file stays in quarantine; there is no way to release it from here.
/// </summary>
public static class FileScanEndpoints
{
    public static IEndpointRouteBuilder MapFileScanEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/file-scans").WithTags("Administration").RequireAuthorization().RequireCurrentUser();
        group.MapGet("/", ListAsync).WithName("ListBlockedFiles");
        group.MapPost("/rescan", RescanAsync).WithName("RescanFile");
        return app;
    }

    private static async Task<IResult> ListAsync(string? status, FileScanService scans, HttpContext http, CancellationToken ct)
    {
        if (!Enum.TryParse<FileScanStatus>(status ?? nameof(FileScanStatus.Failed), ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
        {
            return Results.Problem(title: "Status must be Pending, Infected or Failed.", statusCode: StatusCodes.Status400BadRequest);
        }

        var list = await scans.ListBlockedAsync(http.GetCurrentUser(), parsed, ct);
        return list is null
            ? Results.Problem(title: "Only system admins can see blocked files.", statusCode: StatusCodes.Status403Forbidden)
            : Results.Ok(list.Select(s => new FileScanResponse(
                s.StorageKey, s.FileName, s.CommunityId, s.UploaderId, s.Status.ToString(), s.VirusName, s.LastError, s.Attempts, s.CreatedAt, s.ScannedAt)).ToList());
    }

    private static async Task<IResult> RescanAsync(RescanFileRequest request, FileScanService scans, HttpContext http, CancellationToken ct) =>
        await scans.RescanAsync(http.GetCurrentUser(), request.StorageKey, ct) switch
        {
            RescanStatus.Ok => Results.Accepted(),
            RescanStatus.Forbidden => Results.Problem(title: "Only system admins can rescan files.", statusCode: StatusCodes.Status403Forbidden),
            RescanStatus.NotFailed => Results.Problem(
                title: "Only files whose scan failed can be scanned again.", statusCode: StatusCodes.Status409Conflict),
            _ => Results.NotFound(),
        };
}
