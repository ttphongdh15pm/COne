using System.Security.Claims;

namespace COne.Web.Authentication;

public interface IAccessTokenProvider
{
    /// <summary>A valid access token for the user, refreshed when needed, or null when the session is gone.</summary>
    Task<string?> GetAccessTokenAsync(ClaimsPrincipal user, CancellationToken cancellationToken);
}

public interface ITokenRefresher
{
    Task<UserTokens?> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
}

public sealed class AccessTokenProvider(TokenStore store, ITokenRefresher refresher, TimeProvider timeProvider) : IAccessTokenProvider
{
    /// <summary>Refresh a little before expiry so a request never leaves with an expired token.</summary>
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(60);

    // Keycloak refresh tokens are single-use: refreshes must not run at the same time.
    private static readonly SemaphoreSlim RefreshLock = new(1, 1);

    public async Task<string?> GetAccessTokenAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        var sessionKey = user.FindFirstValue(WebAuthentication.SessionClaim);
        if (sessionKey is null || !store.TryGet(sessionKey, out var tokens))
        {
            return null;
        }

        if (IsFresh(tokens))
        {
            return tokens.AccessToken;
        }

        await RefreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Another request may have refreshed while this one waited.
            if (!store.TryGet(sessionKey, out tokens))
            {
                return null;
            }

            if (IsFresh(tokens))
            {
                return tokens.AccessToken;
            }

            var refreshed = tokens.RefreshToken is null
                ? null
                : await refresher.RefreshAsync(tokens.RefreshToken, cancellationToken).ConfigureAwait(false);
            if (refreshed is null)
            {
                store.Remove(sessionKey);
                return null;
            }

            store.Set(sessionKey, refreshed with { IdToken = refreshed.IdToken ?? tokens.IdToken });
            return refreshed.AccessToken;
        }
        finally
        {
            RefreshLock.Release();
        }
    }

    private bool IsFresh(UserTokens tokens) => tokens.ExpiresAt - RefreshMargin > timeProvider.GetUtcNow();
}
