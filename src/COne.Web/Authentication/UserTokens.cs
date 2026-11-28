using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Caching.Memory;

namespace COne.Web.Authentication;

/// <summary>Tokens of one signed-in browser session. They stay on the server (BFF, ADR-0005).</summary>
public sealed record UserTokens(string AccessToken, string? RefreshToken, string? IdToken, DateTimeOffset ExpiresAt);

/// <summary>
/// Server-side token store keyed by a random session key kept in the auth cookie.
/// In memory: after a restart users sign in again; with several web replicas use sticky sessions (TS-23).
/// </summary>
public sealed class TokenStore(IMemoryCache cache)
{
    /// <summary>Matches the Keycloak idle timeout (8 hours).</summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);

    public void Set(string sessionKey, UserTokens tokens) =>
        cache.Set(CacheKey(sessionKey), tokens, new MemoryCacheEntryOptions { SlidingExpiration = Lifetime });

    public bool TryGet(string sessionKey, [NotNullWhen(true)] out UserTokens? tokens)
    {
        if (cache.TryGetValue(CacheKey(sessionKey), out UserTokens? found) && found is not null)
        {
            tokens = found;
            return true;
        }

        tokens = null;
        return false;
    }

    public void Remove(string sessionKey) => cache.Remove(CacheKey(sessionKey));

    private static string CacheKey(string sessionKey) => "cone-tokens:" + sessionKey;
}
