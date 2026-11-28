using System.Net;
using COne.Web.Localization;
using Microsoft.AspNetCore.Mvc.Testing;

namespace COne.Web.Tests;

public sealed class CultureEndpointTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private HttpClient CreateClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task Setting_a_language_stores_a_cookie_and_returns_to_the_page()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync(new Uri("/culture/set?culture=en&redirectUri=%2Fcalendar", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location?.OriginalString.ShouldBe("/calendar");
        string.Join(";", response.Headers.GetValues("Set-Cookie")).ShouldContain("c%3Den");
    }

    [Fact]
    public async Task Unsupported_language_falls_back_to_vietnamese()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync(new Uri("/culture/set?culture=fr&redirectUri=%2F", UriKind.Relative));

        string.Join(";", response.Headers.GetValues("Set-Cookie")).ShouldContain("c%3Dvi");
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("")]
    public void Redirect_never_leaves_the_site(string redirectUri)
    {
        CultureSelection.SafeLocalPath(redirectUri).ShouldBe("/");
    }

    [Fact]
    public async Task Pages_follow_the_language_cookie()
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/calendar", UriKind.Relative));
        request.Headers.Add("Cookie", ".AspNetCore.Culture=c%3Den%7Cuic%3Den");

        using var response = await client.SendAsync(request);
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("<html lang=\"en\"");
        html.ShouldContain("Calendar");
    }

    [Fact]
    public async Task Default_language_is_vietnamese()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync(new Uri("/", UriKind.Relative));
        var html = await response.Content.ReadAsStringAsync();

        html.ShouldContain("<html lang=\"vi\"");
    }
}
