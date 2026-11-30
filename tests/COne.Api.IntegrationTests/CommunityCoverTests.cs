using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Files;

namespace COne.Api.IntegrationTests;

/// <summary>Cover image upload straight to SeaweedFS through pre-signed URLs (CT-005, CT-020).</summary>
[Trait("Category", "Integration")]
public sealed class CommunityCoverTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

    private static Uri Url(string path) => new(path, UriKind.Relative);

    private static async Task<CommunityResponse> CreateCommunityAsync(HttpClient owner)
    {
        using var response = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Covers", null, CommunityVisibilities.Public));
        return (await response.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
    }

    private static async Task<UploadTicketResponse> StartAsync(HttpClient client, Guid communityId, long size = 12, string type = "image/png")
    {
        using var response = await client.PostAsJsonAsync(
            Url($"/api/communities/{communityId}/cover/uploads"), new StartUploadRequest("cover.png", type, size));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<UploadTicketResponse>()).ShouldNotBeNull();
    }

    private static async Task PutAsync(UploadTicketResponse ticket, byte[] bytes)
    {
        using var browser = new HttpClient();
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(ticket.ContentType);
        using var put = await browser.PutAsync(ticket.Url.ShouldNotBeNull(), content);
        put.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<HttpResponseMessage> CompleteAsync(HttpClient client, Guid communityId, UploadTicketResponse ticket) =>
        await client.PostAsJsonAsync(Url($"/api/communities/{communityId}/cover/uploads/complete"), new CompleteUploadRequest(ticket.Key, null, null));

    [Fact]
    public async Task Owner_uploads_a_cover_that_everyone_can_load()
    {
        using var owner = factory.CreateNewUserClient();
        using var outsider = factory.CreateNewUserClient();
        var community = await CreateCommunityAsync(owner);

        var ticket = await StartAsync(owner, community.Id);
        await PutAsync(ticket, Png);
        using var complete = await CompleteAsync(owner, community.Id, ticket);

        complete.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await complete.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull().CoverImageUrl.ShouldNotBeNull();
        var directory = (await outsider.GetFromJsonAsync<List<CommunityResponse>>(Url("/api/communities"))).ShouldNotBeNull();
        var coverUrl = directory.Single(c => c.Id == community.Id).CoverImageUrl.ShouldNotBeNull();
        using var browser = new HttpClient();
        (await browser.GetByteArrayAsync(new Uri(coverUrl))).ShouldBe(Png);
    }

    [Fact]
    public async Task A_new_cover_replaces_and_deletes_the_old_one()
    {
        using var owner = factory.CreateNewUserClient();
        var community = await CreateCommunityAsync(owner);
        var first = await StartAsync(owner, community.Id);
        await PutAsync(first, Png);
        (await CompleteAsync(owner, community.Id, first)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var firstKey = (await factory.CoverKeyAsync(community.Id)).ShouldNotBeNull();

        var second = await StartAsync(owner, community.Id);
        await PutAsync(second, Png);
        (await CompleteAsync(owner, community.Id, second)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var secondKey = (await factory.CoverKeyAsync(community.Id)).ShouldNotBeNull();

        secondKey.ShouldNotBe(firstKey);
        (await factory.FindStoredAsync(firstKey)).ShouldBeNull();
        (await factory.FindStoredAsync(secondKey)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Removing_the_cover_clears_it()
    {
        using var owner = factory.CreateNewUserClient();
        var community = await CreateCommunityAsync(owner);
        var ticket = await StartAsync(owner, community.Id);
        await PutAsync(ticket, Png);
        (await CompleteAsync(owner, community.Id, ticket)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var key = (await factory.CoverKeyAsync(community.Id)).ShouldNotBeNull();

        using var remove = await owner.DeleteAsync(Url($"/api/communities/{community.Id}/cover"));

        remove.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await remove.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull().CoverImageUrl.ShouldBeNull();
        (await factory.FindStoredAsync(key)).ShouldBeNull();
    }

    [Fact]
    public async Task Only_owners_upload_and_limits_apply()
    {
        using var owner = factory.CreateNewUserClient();
        using var member = factory.CreateNewUserClient();
        var community = await CreateCommunityAsync(owner);
        (await member.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var start = Url($"/api/communities/{community.Id}/cover/uploads");

        using var byMember = await member.PostAsJsonAsync(start, new StartUploadRequest("c.png", "image/png", 10));
        using var tooLarge = await owner.PostAsJsonAsync(start, new StartUploadRequest("c.png", "image/png", 6 * 1024 * 1024));
        using var notImage = await owner.PostAsJsonAsync(start, new StartUploadRequest("c.pdf", "application/pdf", 10));

        byMember.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        tooLarge.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        notImage.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task Completing_checks_what_was_really_stored()
    {
        using var owner = factory.CreateNewUserClient();
        var community = await CreateCommunityAsync(owner);
        var ticket = await StartAsync(owner, community.Id);

        using var nothingUploaded = await CompleteAsync(owner, community.Id, ticket);
        using var foreignKey = await owner.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/cover/uploads/complete"), new CompleteUploadRequest("covers/other/key.png", null, null));

        nothingUploaded.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        foreignKey.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
