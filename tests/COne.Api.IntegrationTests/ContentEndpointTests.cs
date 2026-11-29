using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Content;

namespace COne.Api.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class ContentEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Clean = new("/api/content/clean", UriKind.Relative);

    [Fact]
    public async Task Pasted_html_is_cleaned_with_the_server_whitelist()
    {
        using var user = factory.CreateNewUserClient();

        using var response = await user.PostAsJsonAsync(Clean, new CleanHtmlRequest("<p class=\"MsoNormal\" onclick=\"x()\"><b>Hi</b></p><script>x()</script>", RichTextProfiles.Full));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<CleanHtmlResponse>()).ShouldNotBeNull().Html.ShouldBe("<p><b>Hi</b></p>");
    }

    [Fact]
    public async Task Comment_profile_is_applied()
    {
        using var user = factory.CreateNewUserClient();

        using var response = await user.PostAsJsonAsync(Clean, new CleanHtmlRequest("<h1>Title</h1>", RichTextProfiles.Comment));

        (await response.Content.ReadFromJsonAsync<CleanHtmlResponse>()).ShouldNotBeNull().Html.ShouldBe("Title");
    }

    [Fact]
    public async Task Anonymous_callers_are_rejected()
    {
        using var anonymous = factory.CreateClient();

        using var response = await anonymous.PostAsJsonAsync(Clean, new CleanHtmlRequest("<p>x</p>", RichTextProfiles.Full));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
