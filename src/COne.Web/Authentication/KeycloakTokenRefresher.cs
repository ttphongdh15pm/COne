using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

namespace COne.Web.Authentication;

/// <summary>Exchanges a refresh token at the Keycloak token endpoint (OAuth 2.0 refresh_token grant).</summary>
public sealed class KeycloakTokenRefresher(HttpClient http, IOptionsMonitor<OpenIdConnectOptions> options, TimeProvider timeProvider)
    : ITokenRefresher
{
    public async Task<UserTokens?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var oidc = options.Get(OpenIdConnectDefaults.AuthenticationScheme);
        var configuration = oidc.ConfigurationManager is { } manager
            ? await manager.GetConfigurationAsync(cancellationToken).ConfigureAwait(false)
            : oidc.Configuration;
        if (configuration?.TokenEndpoint is not { Length: > 0 } tokenEndpoint)
        {
            return null;
        }

        using var form = new FormUrlEncodedContent(
        [
            new KeyValuePair<string?, string?>("grant_type", "refresh_token"),
            new KeyValuePair<string?, string?>("refresh_token", refreshToken),
            new KeyValuePair<string?, string?>("client_id", oidc.ClientId),
            new KeyValuePair<string?, string?>("client_secret", oidc.ClientSecret),
        ]);
        using var response = await http.PostAsync(new Uri(tokenEndpoint), form, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var body = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken).ConfigureAwait(false);
        return body?.AccessToken is { Length: > 0 } accessToken
            ? new UserTokens(accessToken, body.RefreshToken, body.IdToken, timeProvider.GetUtcNow().AddSeconds(body.ExpiresIn > 0 ? body.ExpiresIn : 300))
            : null;
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken,
        [property: JsonPropertyName("id_token")] string? IdToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
