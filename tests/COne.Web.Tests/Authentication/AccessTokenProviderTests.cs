using System.Security.Claims;
using COne.Web.Authentication;
using COne.Web.Tests.Support;
using Microsoft.Extensions.Caching.Memory;

namespace COne.Web.Tests.Authentication;

public sealed class AccessTokenProviderTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly TokenStore _store;
    private readonly FixedTimeProvider _time = new(Now);
    private readonly FakeRefresher _refresher = new();

    public AccessTokenProviderTests() => _store = new TokenStore(_cache);

    public void Dispose() => _cache.Dispose();

    private AccessTokenProvider Sut => new(_store, _refresher, _time);

    private static ClaimsPrincipal UserWithSession(string? sessionKey)
    {
        Claim[] claims = sessionKey is null ? [] : [new Claim(WebAuthentication.SessionClaim, sessionKey)];
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    [Fact]
    public async Task Returns_the_stored_token_while_it_is_valid()
    {
        _store.Set("s1", new UserTokens("access-1", "refresh-1", "id-1", Now.AddMinutes(10)));

        var token = await Sut.GetAccessTokenAsync(UserWithSession("s1"), CancellationToken.None);

        token.ShouldBe("access-1");
        _refresher.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Refreshes_a_token_that_is_about_to_expire_and_keeps_the_id_token()
    {
        _store.Set("s1", new UserTokens("access-1", "refresh-1", "id-1", Now.AddSeconds(30)));
        _refresher.Next = new UserTokens("access-2", "refresh-2", null, Now.AddMinutes(15));

        var token = await Sut.GetAccessTokenAsync(UserWithSession("s1"), CancellationToken.None);

        token.ShouldBe("access-2");
        _refresher.LastRefreshToken.ShouldBe("refresh-1");
        _store.TryGet("s1", out var stored).ShouldBeTrue();
        stored.ShouldNotBeNull();
        stored.RefreshToken.ShouldBe("refresh-2");
        stored.IdToken.ShouldBe("id-1");
    }

    [Fact]
    public async Task Failed_refresh_ends_the_session()
    {
        _store.Set("s1", new UserTokens("access-1", "refresh-1", "id-1", Now.AddSeconds(-1)));
        _refresher.Next = null;

        var token = await Sut.GetAccessTokenAsync(UserWithSession("s1"), CancellationToken.None);

        token.ShouldBeNull();
        _store.TryGet("s1", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unknown-session")]
    public async Task No_session_means_no_token(string? sessionKey)
    {
        var token = await Sut.GetAccessTokenAsync(UserWithSession(sessionKey), CancellationToken.None);

        token.ShouldBeNull();
    }

    private sealed class FakeRefresher : ITokenRefresher
    {
        public UserTokens? Next { get; set; }

        public int Calls { get; private set; }

        public string? LastRefreshToken { get; private set; }

        public Task<UserTokens?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
        {
            Calls++;
            LastRefreshToken = refreshToken;
            return Task.FromResult(Next);
        }
    }
}
