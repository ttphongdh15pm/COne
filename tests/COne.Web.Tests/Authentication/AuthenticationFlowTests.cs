using System.Net;
using COne.Web.Tests.Support;

namespace COne.Web.Tests.Authentication;

public sealed class AuthenticationFlowTests(WebFactory factory) : IClassFixture<WebFactory>
{
    [Theory]
    [InlineData("/")]
    [InlineData("/calendar")]
    public async Task Anonymous_page_request_redirects_to_keycloak_with_pkce(string path)
    {
        using var client = factory.CreateAnonymousClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = response.Headers.Location?.ToString() ?? string.Empty;
        location.ShouldStartWith(WebFactory.AuthorizationEndpoint);
        location.ShouldContain("client_id=cone-web");
        location.ShouldContain("response_type=code");
        location.ShouldContain("code_challenge_method=S256");
    }

    [Fact]
    public async Task Login_endpoint_is_public_and_redirects_to_keycloak()
    {
        using var client = factory.CreateAnonymousClient();

        using var response = await client.GetAsync(new Uri("/account/login?returnUrl=%2Fcalendar", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location?.ToString().ShouldStartWith(WebFactory.AuthorizationEndpoint);
    }

    [Fact]
    public async Task Signed_in_user_sees_the_page_with_their_name()
    {
        using var client = factory.CreateSignedInClient("Lan Tran");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
        request.Headers.Add("Cookie", ".AspNetCore.Culture=c%3Den%7Cuic%3Den");

        using var response = await client.SendAsync(request);
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("Lan Tran");
        html.ShouldContain("Sign out");
    }

    [Fact]
    public async Task Access_denied_page_is_public()
    {
        using var client = factory.CreateAnonymousClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/account/denied?reason=DomainNotAllowed", UriKind.Relative));
        request.Headers.Add("Cookie", ".AspNetCore.Culture=c%3Den%7Cuic%3Den");

        using var response = await client.SendAsync(request);
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("not allowed to use COne");
    }

    [Fact]
    public async Task Logout_requires_an_antiforgery_token()
    {
        using var client = factory.CreateSignedInClient();

        using var response = await client.PostAsync(new Uri("/account/logout", UriKind.Relative), new FormUrlEncodedContent([]));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Health_endpoint_is_public()
    {
        using var client = factory.CreateAnonymousClient();

        using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
