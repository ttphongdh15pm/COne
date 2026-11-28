using System.Net.Http.Headers;
using System.Net.Http.Json;
using COne.Contracts.Users;
using COne.Web.Authentication;
using Microsoft.AspNetCore.Components.Authorization;

namespace COne.Web.Api;

/// <summary>Typed client for COne.Api. Every call carries the signed-in user's access token.</summary>
public interface IConeApiClient
{
    Task<MeResponse?> GetMeAsync(CancellationToken cancellationToken);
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
