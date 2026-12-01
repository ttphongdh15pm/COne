using System.Net;
using COne.Web.Authentication;
using COne.Web.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace COne.Web.Tests.Authentication;

public sealed class SignInCompletionTests
{
    private static SignInCompletion Create(StubHttpHandler handler) =>
        new(new StubHttpClientFactory(handler), NullLogger<SignInCompletion>.Instance);

    [Fact]
    public async Task Allowed_user_signs_in_and_gets_their_saved_language()
    {
        var handler = StubHttpHandler.Returning(
            HttpStatusCode.OK,
            """{"id":"0195f3a2-0000-7000-8000-000000000001","email":"a@tma.com.vn","displayName":"A","locale":"en","timeZoneId":"Asia/Ho_Chi_Minh"}""");

        var outcome = await Create(handler).CompleteAsync("access-token", CancellationToken.None);

        outcome.Status.ShouldBe(SignInStatus.Ok);
        outcome.Locale.ShouldBe("en");
        handler.Requests.Single().RequestUri?.ToString().ShouldBe("http://api.test/api/me");
        handler.Requests.Single().Headers.Authorization?.ToString().ShouldBe("Bearer access-token");
    }

    [Fact]
    public async Task Email_domain_rejected_by_the_api_stops_the_sign_in()
    {
        var outcome = await Create(StubHttpHandler.Returning(HttpStatusCode.Forbidden)).CompleteAsync("t", CancellationToken.None);

        outcome.Status.ShouldBe(SignInStatus.DomainNotAllowed);
    }

    [Fact]
    public async Task A_locked_account_is_told_so_and_admins_are_recognised()
    {
        var locked = await Create(StubHttpHandler.Returning(
                HttpStatusCode.Forbidden, """{"type":"https://cone/errors/account-locked","title":"Your account is locked.","status":403}"""))
            .CompleteAsync("t", CancellationToken.None);
        locked.Status.ShouldBe(SignInStatus.AccountLocked);

        var admin = await Create(StubHttpHandler.Returning(
                HttpStatusCode.OK,
                """{"id":"0195f3a2-0000-7000-8000-000000000001","email":"a@tma.com.vn","displayName":"A","locale":"en","timeZoneId":"UTC","isSystemAdmin":true}"""))
            .CompleteAsync("t", CancellationToken.None);
        admin.IsSystemAdmin.ShouldBeTrue();
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task Api_errors_stop_the_sign_in(HttpStatusCode status)
    {
        var outcome = await Create(StubHttpHandler.Returning(status)).CompleteAsync("t", CancellationToken.None);

        outcome.Status.ShouldBe(SignInStatus.ApiUnavailable);
    }

    [Fact]
    public async Task Unreachable_api_stops_the_sign_in()
    {
        var handler = new StubHttpHandler(_ => throw new HttpRequestException("connection refused"));

        var outcome = await Create(handler).CompleteAsync("t", CancellationToken.None);

        outcome.Status.ShouldBe(SignInStatus.ApiUnavailable);
    }
}
