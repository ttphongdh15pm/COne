using COne.Api.Authorization;
using COne.Api.Storage;
using COne.Application.Communities;
using COne.Application.Files;
using COne.Contracts.Communities;
using COne.Domain.Communities;

namespace COne.Api.Endpoints;

/// <summary>Communities: directory, create, read, edit, archive, join (FR-10, CT-020).</summary>
public static class CommunityEndpoints
{
    public static IEndpointRouteBuilder MapCommunityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/communities").WithTags("Communities").RequireAuthorization();

        group.MapGet("/", ListAsync).RequireCurrentUser().WithName("ListCommunities");
        group.MapPost("/", CreateAsync).RequireCurrentUser().WithName("CreateCommunity");

        group.MapGet("/{communityId:guid}", GetAsync)
            .RequireCommunityPermission(CommunityPermission.ViewCommunity)
            .WithName("GetCommunity");
        group.MapPut("/{communityId:guid}", UpdateAsync)
            .RequireCommunityPermission(CommunityPermission.EditCommunity)
            .WithName("UpdateCommunity");
        group.MapPost("/{communityId:guid}/archive", (Guid communityId, CommunityService service, CoverImages covers, HttpContext http, CancellationToken ct) =>
                SetArchivedAsync(communityId, archived: true, service, covers, http, ct))
            .RequireCommunityPermission(CommunityPermission.EditCommunity)
            .WithName("ArchiveCommunity");
        group.MapPost("/{communityId:guid}/restore", (Guid communityId, CommunityService service, CoverImages covers, HttpContext http, CancellationToken ct) =>
                SetArchivedAsync(communityId, archived: false, service, covers, http, ct))
            .RequireCommunityPermission(CommunityPermission.EditCommunity)
            .WithName("RestoreCommunity");
        group.MapPost("/{communityId:guid}/join", JoinAsync)
            .RequireCommunityPermission(CommunityPermission.JoinDirectly)
            .WithName("JoinCommunity");

        return app;
    }

    private static async Task<IResult> ListAsync(CommunityService service, CoverImages covers, HttpContext http, CancellationToken cancellationToken)
    {
        var entries = await service.ListDirectoryAsync(http.GetCurrentUser(), cancellationToken);
        var scans = await covers.ScansAsync(entries.Select(e => e.Community), cancellationToken);
        return Results.Ok(entries.Select(e => ToResponse(covers, scans, e.Community, e.MyRole, null) with { JoinRequestPending = e.JoinRequestPending }).ToList());
    }

    private static async Task<IResult> CreateAsync(
        CreateCommunityRequest request, CommunityService service, CoverImages covers, HttpContext http, CancellationToken cancellationToken)
    {
        if (!TryParseVisibility(request.Visibility, out var visibility))
        {
            return InvalidVisibility();
        }

        try
        {
            var result = await service.CreateAsync(http.GetCurrentUser(), request.Name, request.Description, visibility, cancellationToken);
            if (result is not { Status: CreateCommunityStatus.Created, Community: { } community, DefaultChannel: { } channel })
            {
                return Results.Problem(
                    title: "You have reached the maximum number of communities you can create.",
                    statusCode: StatusCodes.Status409Conflict,
                    type: "https://cone/errors/community-limit");
            }

            return Results.Created($"/api/communities/{community.Id}", await ToResponseAsync(covers, community, MembershipRole.Owner, channel.Id, cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private static async Task<IResult> GetAsync(Guid communityId, CommunityService service, CoverImages covers, HttpContext http, CancellationToken cancellationToken)
    {
        var community = await service.FindAsync(communityId, cancellationToken);
        if (community is null)
        {
            return Results.NotFound();
        }

        var role = await service.FindActiveRoleAsync(http.GetCurrentUser(), communityId, cancellationToken);
        return Results.Ok(await ToResponseAsync(covers, community, role, null, cancellationToken));
    }

    private static async Task<IResult> UpdateAsync(
        Guid communityId, UpdateCommunityRequest request, CommunityService service, CoverImages covers, HttpContext http, CancellationToken cancellationToken)
    {
        if (!TryParseVisibility(request.Visibility, out var visibility))
        {
            return InvalidVisibility();
        }

        try
        {
            var community = await service.UpdateAsync(communityId, request.Name, request.Description, visibility, cancellationToken);
            return community is null
                ? Results.NotFound()
                : Results.Ok(await ToResponseAsync(covers, community, await service.FindActiveRoleAsync(http.GetCurrentUser(), communityId, cancellationToken), null, cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return Results.Problem(title: exception.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private static async Task<IResult> SetArchivedAsync(
        Guid communityId, bool archived, CommunityService service, CoverImages covers, HttpContext http, CancellationToken cancellationToken)
    {
        var community = await service.SetArchivedAsync(communityId, archived, cancellationToken);
        return community is null
            ? Results.NotFound()
            : Results.Ok(await ToResponseAsync(covers, community, await service.FindActiveRoleAsync(http.GetCurrentUser(), communityId, cancellationToken), null, cancellationToken));
    }

    private static async Task<IResult> JoinAsync(Guid communityId, CommunityService service, CoverImages covers, HttpContext http, CancellationToken cancellationToken)
    {
        if (!await service.JoinAsync(http.GetCurrentUser(), communityId, cancellationToken))
        {
            return Results.Problem(title: "This community cannot be joined.", statusCode: StatusCodes.Status409Conflict);
        }

        var community = await service.FindAsync(communityId, cancellationToken);
        return community is null ? Results.NotFound() : Results.Ok(await ToResponseAsync(covers, community, MembershipRole.Member, null, cancellationToken));
    }

    private static bool TryParseVisibility(string? value, out CommunityVisibility visibility) =>
        Enum.TryParse(value, ignoreCase: true, out visibility) && Enum.IsDefined(visibility);

    private static IResult InvalidVisibility() =>
        Results.Problem(title: "Visibility must be Public, Private or InviteOnly.", statusCode: StatusCodes.Status400BadRequest);

    internal static async Task<CommunityResponse> ToResponseAsync(
        CoverImages covers, Community community, MembershipRole? role, Guid? defaultChannelId, CancellationToken cancellationToken) =>
        ToResponse(covers, await covers.ScansAsync([community], cancellationToken), community, role, defaultChannelId);

    internal static CommunityResponse ToResponse(
        CoverImages covers, FileScanStatuses scans, Community community, MembershipRole? role, Guid? defaultChannelId) =>
        new(community.Id, community.Name, community.Slug, community.Description, community.Visibility.ToString(),
            community.IsArchived, role?.ToString(), defaultChannelId, CoverImageUrl: covers.UrlFor(community, scans),
            CoverScanStatus: community.CoverImageKey is { } key ? scans[key].ToString() : null);
}
