using System.Net.Http.Headers;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Users;
using COne.Web.Authentication;
using Microsoft.AspNetCore.Components.Authorization;

namespace COne.Web.Api;

/// <summary>Typed client for COne.Api. Every call carries the signed-in user's access token.</summary>
public interface IConeApiClient
{
    Task<MeResponse?> GetMeAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CommunityResponse>> ListCommunitiesAsync(CancellationToken cancellationToken);

    Task<ApiResult<CommunityResponse>> GetCommunityAsync(Guid communityId, CancellationToken cancellationToken);

    /// <summary>409 Conflict means the user reached the community limit.</summary>
    Task<ApiResult<CommunityResponse>> CreateCommunityAsync(CreateCommunityRequest request, CancellationToken cancellationToken);

    Task<ApiResult<CommunityResponse>> UpdateCommunityAsync(Guid communityId, UpdateCommunityRequest request, CancellationToken cancellationToken);

    Task<ApiResult<CommunityResponse>> SetCommunityArchivedAsync(Guid communityId, bool archived, CancellationToken cancellationToken);

    Task<ApiResult<CommunityResponse>> JoinCommunityAsync(Guid communityId, CancellationToken cancellationToken);

    /// <summary>Empty when the user may not read the community's channels.</summary>
    Task<IReadOnlyList<ChannelResponse>> ListChannelsAsync(Guid communityId, CancellationToken cancellationToken);

    /// <summary>409 Conflict means the name is taken.</summary>
    Task<ApiResult<ChannelResponse>> CreateChannelAsync(Guid communityId, CreateChannelRequest request, CancellationToken cancellationToken);

    Task<ApiResult<ChannelResponse>> UpdateChannelAsync(
        Guid communityId, Guid channelId, UpdateChannelRequest request, CancellationToken cancellationToken);

    Task<ApiResult<ChannelResponse>> SetChannelArchivedAsync(Guid communityId, Guid channelId, bool archived, CancellationToken cancellationToken);

    Task<ApiResult<List<ChannelResponse>>> ReorderChannelsAsync(Guid communityId, ReorderChannelsRequest request, CancellationToken cancellationToken);
}

/// <summary>Thrown when the user's tokens are gone (expired session, web app restarted): the page should sign in again.</summary>
public sealed class SessionExpiredException : Exception
{
    public SessionExpiredException()
        : base("The sign-in session has expired.")
    {
    }

    public SessionExpiredException(string message)
        : base(message)
    {
    }

    public SessionExpiredException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class ConeApiClient(HttpClient http, AuthenticationStateProvider authenticationState, IAccessTokenProvider tokens)
    : IConeApiClient
{
    public async Task<MeResponse?> GetMeAsync(CancellationToken cancellationToken)
    {
        using var request = await CreateRequestAsync(HttpMethod.Get, "api/me", cancellationToken).ConfigureAwait(false);
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<MeResponse>(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CommunityResponse>> ListCommunitiesAsync(CancellationToken cancellationToken)
    {
        var result = await SendAsync<List<CommunityResponse>>(HttpMethod.Get, "api/communities", null, cancellationToken).ConfigureAwait(false);
        return result.Value ?? [];
    }

    public Task<ApiResult<CommunityResponse>> GetCommunityAsync(Guid communityId, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Get, $"api/communities/{communityId}", null, cancellationToken);

    public Task<ApiResult<CommunityResponse>> CreateCommunityAsync(CreateCommunityRequest request, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Post, "api/communities", request, cancellationToken);

    public Task<ApiResult<CommunityResponse>> UpdateCommunityAsync(
        Guid communityId, UpdateCommunityRequest request, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Put, $"api/communities/{communityId}", request, cancellationToken);

    public Task<ApiResult<CommunityResponse>> SetCommunityArchivedAsync(Guid communityId, bool archived, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Post, $"api/communities/{communityId}/{(archived ? "archive" : "restore")}", null, cancellationToken);

    public Task<ApiResult<CommunityResponse>> JoinCommunityAsync(Guid communityId, CancellationToken cancellationToken) =>
        SendAsync<CommunityResponse>(HttpMethod.Post, $"api/communities/{communityId}/join", null, cancellationToken);

    public async Task<IReadOnlyList<ChannelResponse>> ListChannelsAsync(Guid communityId, CancellationToken cancellationToken)
    {
        var result = await SendAsync<List<ChannelResponse>>(HttpMethod.Get, $"api/communities/{communityId}/channels", null, cancellationToken)
            .ConfigureAwait(false);
        return result.Value ?? [];
    }

    public Task<ApiResult<ChannelResponse>> CreateChannelAsync(Guid communityId, CreateChannelRequest request, CancellationToken cancellationToken) =>
        SendAsync<ChannelResponse>(HttpMethod.Post, $"api/communities/{communityId}/channels", request, cancellationToken);

    public Task<ApiResult<ChannelResponse>> UpdateChannelAsync(
        Guid communityId, Guid channelId, UpdateChannelRequest request, CancellationToken cancellationToken) =>
        SendAsync<ChannelResponse>(HttpMethod.Put, $"api/communities/{communityId}/channels/{channelId}", request, cancellationToken);

    public Task<ApiResult<ChannelResponse>> SetChannelArchivedAsync(
        Guid communityId, Guid channelId, bool archived, CancellationToken cancellationToken) =>
        SendAsync<ChannelResponse>(
            HttpMethod.Post, $"api/communities/{communityId}/channels/{channelId}/{(archived ? "archive" : "restore")}", null, cancellationToken);

    public Task<ApiResult<List<ChannelResponse>>> ReorderChannelsAsync(
        Guid communityId, ReorderChannelsRequest request, CancellationToken cancellationToken) =>
        SendAsync<List<ChannelResponse>>(HttpMethod.Put, $"api/communities/{communityId}/channels/order", request, cancellationToken);

    /// <summary>Business failures (4xx except 401) come back as a result; 401 and 5xx throw.</summary>
    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
        where T : class
    {
        using var request = await CreateRequestAsync(method, path, cancellationToken).ConfigureAwait(false);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            throw new SessionExpiredException();
        }

        if ((int)response.StatusCode is >= 400 and < 500)
        {
            return new ApiResult<T>(response.StatusCode, null);
        }

        response.EnsureSuccessStatusCode();
        var value = await response.Content.ReadFromJsonAsync<T>(cancellationToken).ConfigureAwait(false);
        return new ApiResult<T>(response.StatusCode, value);
    }

    private async Task<HttpRequestMessage> CreateRequestAsync(HttpMethod method, string path, CancellationToken cancellationToken)
    {
        var state = await authenticationState.GetAuthenticationStateAsync().ConfigureAwait(false);
        var accessToken = await tokens.GetAccessTokenAsync(state.User, cancellationToken).ConfigureAwait(false)
            ?? throw new SessionExpiredException();

        var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }
}
