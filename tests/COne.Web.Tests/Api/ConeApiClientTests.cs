using System.Net;
using System.Security.Claims;
using COne.Web.Api;
using COne.Web.Authentication;
using COne.Web.Tests.Support;

namespace COne.Web.Tests.Api;

public sealed class ConeApiClientTests
{
    private static readonly ClaimsPrincipal User = new(new ClaimsIdentity([new Claim("sub", "s")], "test"));

    [Fact]
    public async Task Calls_carry_the_users_access_token()
    {
        var handler = StubHttpHandler.Returning(
            HttpStatusCode.OK,
            """{"id":"0195f3a2-0000-7000-8000-000000000001","email":"a@tma.com.vn","displayName":"A","locale":"vi","timeZoneId":"Asia/Ho_Chi_Minh"}""");
        var client = new ConeApiClient(
            new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") },
            new FixedAuthenticationStateProvider(User),
            new FixedTokens("token-123"));

        var me = await client.GetMeAsync(CancellationToken.None);

        me.ShouldNotBeNull();
        me.Email.ShouldBe("a@tma.com.vn");
        handler.Requests.Single().Headers.Authorization?.ToString().ShouldBe("Bearer token-123");
    }

    [Fact]
    public async Task Missing_session_asks_the_user_to_sign_in_again()
    {
        var client = new ConeApiClient(
            new HttpClient(StubHttpHandler.Returning(HttpStatusCode.OK)) { BaseAddress = new Uri("http://api.test/") },
            new FixedAuthenticationStateProvider(User),
            new FixedTokens(null));

        await Should.ThrowAsync<SessionExpiredException>(() => client.GetMeAsync(CancellationToken.None));
    }

    private sealed class FixedTokens(string? token) : IAccessTokenProvider
    {
        public Task<string?> GetAccessTokenAsync(ClaimsPrincipal user, CancellationToken cancellationToken) => Task.FromResult(token);
    }
}
