using System.Net;
using COne.Contracts.Communities;
using COne.Contracts.Users;
using COne.Web.Api;

namespace COne.Web.Tests.Communities;

/// <summary>In-memory Api for component tests. Set the results, then inspect what the page sent.</summary>
internal sealed class FakeConeApiClient : IConeApiClient
{
    public List<CommunityResponse> Directory { get; } = [];

    public ApiResult<CommunityResponse> Community { get; set; } = new(HttpStatusCode.NotFound, null);

    public ApiResult<CommunityResponse>? CreateResult { get; set; }

    public CreateCommunityRequest? Created { get; private set; }

    public UpdateCommunityRequest? Updated { get; private set; }

    public bool? Archived { get; private set; }

    public bool Joined { get; private set; }

    public Task<MeResponse?> GetMeAsync(CancellationToken cancellationToken) => Task.FromResult<MeResponse?>(null);

    public Task<IReadOnlyList<CommunityResponse>> ListCommunitiesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CommunityResponse>>(Directory);

    public Task<ApiResult<CommunityResponse>> GetCommunityAsync(Guid communityId, CancellationToken cancellationToken) =>
        Task.FromResult(Community);

    public Task<ApiResult<CommunityResponse>> CreateCommunityAsync(CreateCommunityRequest request, CancellationToken cancellationToken)
    {
        Created = request;
        return Task.FromResult(CreateResult ?? new ApiResult<CommunityResponse>(HttpStatusCode.Created, Sample(request.Name, "Owner")));
    }

    public Task<ApiResult<CommunityResponse>> UpdateCommunityAsync(
        Guid communityId, UpdateCommunityRequest request, CancellationToken cancellationToken)
    {
        Updated = request;
        return Task.FromResult(new ApiResult<CommunityResponse>(HttpStatusCode.OK, Sample(request.Name, "Owner") with { Id = communityId }));
    }

    public Task<ApiResult<CommunityResponse>> SetCommunityArchivedAsync(Guid communityId, bool archived, CancellationToken cancellationToken)
    {
        Archived = archived;
        var current = Community.Value ?? Sample("Archived", "Owner");
        return Task.FromResult(new ApiResult<CommunityResponse>(HttpStatusCode.OK, current with { IsArchived = archived }));
    }

    public Task<ApiResult<CommunityResponse>> JoinCommunityAsync(Guid communityId, CancellationToken cancellationToken)
    {
        Joined = true;
        var current = Community.Value ?? Sample("Joined", null);
        return Task.FromResult(new ApiResult<CommunityResponse>(HttpStatusCode.OK, current with { MyRole = "Member" }));
    }

    public List<ChannelResponse> Channels { get; } = [];

    public HttpStatusCode ChannelStatus { get; set; } = HttpStatusCode.OK;

    public List<Guid>? Reordered { get; private set; }

    public UpdateChannelRequest? ChannelUpdate { get; private set; }

    public Task<IReadOnlyList<ChannelResponse>> ListChannelsAsync(Guid communityId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ChannelResponse>>([.. Channels]);

    public Task<ApiResult<ChannelResponse>> CreateChannelAsync(Guid communityId, CreateChannelRequest request, CancellationToken cancellationToken)
    {
        if (ChannelStatus != HttpStatusCode.OK)
        {
            return Task.FromResult(new ApiResult<ChannelResponse>(ChannelStatus, null));
        }

        var channel = new ChannelResponse(Guid.CreateVersion7(), request.Name, false, request.MembersCanPost, Channels.Count, false);
        Channels.Add(channel);
        return Task.FromResult(new ApiResult<ChannelResponse>(HttpStatusCode.Created, channel));
    }

    public Task<ApiResult<ChannelResponse>> UpdateChannelAsync(
        Guid communityId, Guid channelId, UpdateChannelRequest request, CancellationToken cancellationToken)
    {
        ChannelUpdate = request;
        var channel = Channels.Single(c => c.Id == channelId) with { Name = request.Name, MembersCanPost = request.MembersCanPost };
        return Task.FromResult(new ApiResult<ChannelResponse>(HttpStatusCode.OK, channel));
    }

    public Task<ApiResult<ChannelResponse>> SetChannelArchivedAsync(
        Guid communityId, Guid channelId, bool archived, CancellationToken cancellationToken) =>
        Task.FromResult(new ApiResult<ChannelResponse>(HttpStatusCode.OK, Channels.Single(c => c.Id == channelId) with { IsArchived = archived }));

    public Task<ApiResult<List<ChannelResponse>>> ReorderChannelsAsync(
        Guid communityId, ReorderChannelsRequest request, CancellationToken cancellationToken)
    {
        Reordered = [.. request.ChannelIds];
        List<ChannelResponse> ordered = [.. request.ChannelIds.Select((id, i) => Channels.Single(c => c.Id == id) with { SortOrder = i })];
        return Task.FromResult(new ApiResult<List<ChannelResponse>>(HttpStatusCode.OK, ordered));
    }

    public static ChannelResponse General() => new(Guid.CreateVersion7(), ChannelNames.Default, true, false, 0, false);

    public static CommunityResponse Sample(
        string name, string? role, string visibility = CommunityVisibilities.Public, bool archived = false) =>
        new(Guid.CreateVersion7(), name, name.ToLowerInvariant().Replace(' ', '-'), "About " + name, visibility, archived, role, null);
}
