using COne.Api.Authorization;
using COne.Application.Communities;
using COne.Contracts.Communities;
using COne.Domain.Communities;

namespace COne.Api.Endpoints;

/// <summary>Channels in a community (FR-11, CT-021).</summary>
public static class ChannelEndpoints
{
    public static IEndpointRouteBuilder MapChannelEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/communities/{communityId:guid}/channels").WithTags("Channels").RequireAuthorization();

        group.MapGet("/", ListAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("ListChannels");
        group.MapPost("/", CreateAsync).RequireCommunityPermission(CommunityPermission.ManageChannels).WithName("CreateChannel");
        group.MapPut("/order", ReorderAsync).RequireCommunityPermission(CommunityPermission.ManageChannels).WithName("ReorderChannels");
        group.MapPut("/{channelId:guid}", UpdateAsync).RequireCommunityPermission(CommunityPermission.ManageChannels).WithName("UpdateChannel");
        group.MapPost("/{channelId:guid}/archive", (Guid communityId, Guid channelId, ChannelService service, CancellationToken ct) =>
                SetArchivedAsync(communityId, channelId, archived: true, service, ct))
            .RequireCommunityPermission(CommunityPermission.ManageChannels)
            .WithName("ArchiveChannel");
        group.MapPost("/{channelId:guid}/restore", (Guid communityId, Guid channelId, ChannelService service, CancellationToken ct) =>
                SetArchivedAsync(communityId, channelId, archived: false, service, ct))
            .RequireCommunityPermission(CommunityPermission.ManageChannels)
            .WithName("RestoreChannel");

        return app;
    }

    private static async Task<IResult> ListAsync(Guid communityId, ChannelService service, CancellationToken cancellationToken) =>
        Results.Ok((await service.ListAsync(communityId, cancellationToken)).Select(ToResponse).ToList());

    private static async Task<IResult> CreateAsync(
        Guid communityId, CreateChannelRequest request, ChannelService service, CancellationToken cancellationToken)
    {
        var outcome = await service.CreateAsync(communityId, request.Name, request.MembersCanPost, cancellationToken);
        return outcome is { Status: ChannelStatus.Ok, Channel: { } channel }
            ? Results.Created($"/api/communities/{communityId}/channels/{channel.Id}", ToResponse(channel))
            : ToProblem(outcome.Status);
    }

    private static async Task<IResult> UpdateAsync(
        Guid communityId, Guid channelId, UpdateChannelRequest request, ChannelService service, CancellationToken cancellationToken)
    {
        var outcome = await service.UpdateAsync(communityId, channelId, request.Name, request.MembersCanPost, cancellationToken);
        return outcome is { Status: ChannelStatus.Ok, Channel: { } channel } ? Results.Ok(ToResponse(channel)) : ToProblem(outcome.Status);
    }

    private static async Task<IResult> SetArchivedAsync(
        Guid communityId, Guid channelId, bool archived, ChannelService service, CancellationToken cancellationToken)
    {
        var outcome = await service.SetArchivedAsync(communityId, channelId, archived, cancellationToken);
        return outcome is { Status: ChannelStatus.Ok, Channel: { } channel } ? Results.Ok(ToResponse(channel)) : ToProblem(outcome.Status);
    }

    private static async Task<IResult> ReorderAsync(
        Guid communityId, ReorderChannelsRequest request, ChannelService service, CancellationToken cancellationToken)
    {
        var ordered = await service.ReorderAsync(communityId, request.ChannelIds ?? [], cancellationToken);
        return ordered is null
            ? Results.Problem(title: "The new order must list every channel of the community once.", statusCode: StatusCodes.Status400BadRequest)
            : Results.Ok(ordered.Select(ToResponse).ToList());
    }

    private static IResult ToProblem(ChannelStatus status) => status switch
    {
        ChannelStatus.NotFound => Results.NotFound(),
        ChannelStatus.DuplicateName => Results.Problem(
            title: "A channel with this name already exists.", statusCode: StatusCodes.Status409Conflict, type: "https://cone/errors/channel-name-taken"),
        ChannelStatus.CannotArchiveDefault => Results.Problem(
            title: "The default channel cannot be archived.", statusCode: StatusCodes.Status409Conflict, type: "https://cone/errors/default-channel"),
        _ => Results.Problem(title: "Enter a channel name of at most 100 characters.", statusCode: StatusCodes.Status400BadRequest),
    };

    private static ChannelResponse ToResponse(Channel channel) =>
        new(channel.Id, channel.Name, channel.IsDefault, channel.MembersCanPost, channel.SortOrder, channel.IsArchived);
}
