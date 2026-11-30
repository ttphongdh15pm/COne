using COne.Api.Authorization;
using COne.Api.Storage;
using COne.Application.Communities;
using COne.Application.Files;
using COne.Domain.Communities;

namespace COne.Api.Endpoints;

/// <summary>Cover image of a community (CT-020): the owner uploads it straight to storage, then it replaces the old one.</summary>
public static partial class CommunityCoverEndpoints
{
    public static IEndpointRouteBuilder MapCommunityCoverEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/communities/{communityId:guid}/cover").WithTags("Communities").RequireAuthorization();

        group.MapUploadRoutes(CoverImages.Purpose, CommunityPermission.EditCommunity, (communityId, stored, _, http, ct) =>
            SetAsync(communityId, stored.Key, http, ct));
        group.MapDelete("/", (Guid communityId, HttpContext http, CancellationToken ct) => SetAsync(communityId, null, http, ct))
            .RequireCommunityPermission(CommunityPermission.EditCommunity)
            .WithName("RemoveCommunityCover");

        return app;
    }

    private static async Task<IResult> SetAsync(Guid communityId, string? key, HttpContext http, CancellationToken cancellationToken)
    {
        var services = http.RequestServices;
        var communities = services.GetRequiredService<CommunityService>();
        var (community, previous) = await communities.SetCoverImageAsync(communityId, key, cancellationToken);
        if (community is null)
        {
            return Results.NotFound();
        }

        if (previous is not null && previous != key)
        {
            try
            {
                await services.GetRequiredService<IFileStorage>().DeleteAsync(StorageBucket.Uploads, previous, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // The new cover is saved; an orphaned old file is only wasted space.
                LogOldCoverNotDeleted(services.GetRequiredService<ILogger<CoverImages>>(), communityId, exception.Message);
            }
        }

        var role = await communities.FindActiveRoleAsync(http.GetCurrentUser(), communityId, cancellationToken);
        return Results.Ok(await CommunityEndpoints.ToResponseAsync(services.GetRequiredService<CoverImages>(), community, role, null, cancellationToken));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete the previous cover image of community {CommunityId}: {Reason}")]
    private static partial void LogOldCoverNotDeleted(ILogger logger, Guid communityId, string reason);
}
