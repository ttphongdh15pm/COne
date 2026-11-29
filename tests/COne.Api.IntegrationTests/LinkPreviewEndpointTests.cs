using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Content;
using COne.Infrastructure.Content;
using Microsoft.Extensions.Configuration;

namespace COne.Api.IntegrationTests;

/// <summary>Link previews for comments (CT-042).</summary>
[Trait("Category", "Integration")]
public sealed class LinkPreviewEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Previews = new("/api/content/link-previews", UriKind.Relative);

    [Fact]
    public async Task Titles_are_returned_when_known_and_empty_otherwise()
    {
        factory.LinkPreviews.Titles["https://wiki.test/page"] = "Team wiki";
        using var client = factory.CreateNewUserClient();

        using var response = await client.PostAsJsonAsync(Previews, new LinkPreviewRequest(["https://wiki.test/page", "https://unknown.test/", "javascript:alert(1)"]));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var previews = (await response.Content.ReadFromJsonAsync<List<LinkPreviewResponse>>()).ShouldNotBeNull();
        previews.Count.ShouldBe(2);
        previews[0].ShouldBe(new LinkPreviewResponse("https://wiki.test/page", "wiki.test", "Team wiki"));
        previews[1].Title.ShouldBeNull();
    }

    [Fact]
    public async Task Too_many_links_are_rejected()
    {
        using var client = factory.CreateNewUserClient();

        using var response = await client.PostAsJsonAsync(Previews, new LinkPreviewRequest([.. Enumerable.Range(0, 6).Select(i => $"https://x{i}.test/")]));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Anonymous_callers_get_nothing()
    {
        using var client = factory.CreateClient();

        (await client.PostAsJsonAsync(Previews, new LinkPreviewRequest(["https://wiki.test/"]))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Each_user_is_limited_to_thirty_requests_a_minute()
    {
        using var client = factory.CreateNewUserClient();
        using var other = factory.CreateNewUserClient();
        var request = new LinkPreviewRequest(["https://wiki.test/"]);

        for (var i = 0; i < 30; i++)
        {
            (await client.PostAsJsonAsync(Previews, request)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await client.PostAsJsonAsync(Previews, request)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await other.PostAsJsonAsync(Previews, request)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public void Options_read_internal_hosts_from_an_array_or_a_list()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["LinkPreview:InternalHosts:0"] = "Wiki.TMA.com.vn",
            ["LinkPreview:InternalHostList"] = "*.corp.test, intranet",
        }).Build();

        var options = LinkPreviewOptions.From(configuration);

        options.InternalHosts.ShouldBe(["wiki.tma.com.vn", "*.corp.test", "intranet"], ignoreOrder: true);
        options.Enabled.ShouldBeTrue();
    }
}
