using System.Net;
using System.Text.RegularExpressions;
using COne.Web.Tests.Support;

namespace COne.Web.Tests.Security;

/// <summary>
/// The proxy's Content-Security-Policy allows scripts only from files on COne's own origin (CT-111, TS-16). An inline
/// script or an inline event handler in a page would be blocked in the browser, so pages must not contain any.
/// </summary>
public sealed partial class ContentSecurityPolicyTests(WebFactory factory) : IClassFixture<WebFactory>
{
    [Theory]
    [InlineData("/", true)]
    [InlineData("/account/denied?reason=DomainNotAllowed", false)]
    public async Task Page_has_no_inline_script_or_event_handler(string path, bool signedIn)
    {
        using var client = signedIn ? factory.CreateSignedInClient() : factory.CreateAnonymousClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Add("Cookie", ".AspNetCore.Culture=c%3Den%7Cuic%3Den");

        using var response = await client.SendAsync(request);
        var html = await response.Content.ReadAsStringAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("<script");
        InlineScript().Matches(html).Select(match => match.Value).ShouldBeEmpty();
        InlineEventHandler().Matches(html).Select(match => match.Value).ShouldBeEmpty();
    }

    // A <script> tag without a src attribute (an inline script or an import map).
    [GeneratedRegex("""<script(?![^>]*\ssrc\s*=)[^>]*>""", RegexOptions.IgnoreCase)]
    private static partial Regex InlineScript();

    // An on* attribute inside a tag, such as onclick="...".
    [GeneratedRegex("""<[a-z][^>]*\son[a-z]+\s*=""", RegexOptions.IgnoreCase)]
    private static partial Regex InlineEventHandler();
}
