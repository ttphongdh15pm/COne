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

    public static CommunityResponse Sample(
        string name, string? role, string visibility = CommunityVisibilities.Public, bool archived = false) =>
        new(Guid.CreateVersion7(), name, name.ToLowerInvariant().Replace(' ', '-'), "About " + name, visibility, archived, role, null);
}
