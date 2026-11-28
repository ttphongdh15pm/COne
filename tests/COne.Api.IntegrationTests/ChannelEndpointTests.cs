using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Communities;

namespace COne.Api.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class ChannelEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private static Uri Channels(Guid communityId, string suffix = "") => Url($"/api/communities/{communityId}/channels{suffix}");

    private static async Task<CommunityResponse> CreateCommunityAsync(HttpClient owner, string visibility = CommunityVisibilities.Public)
    {
        using var response = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Channels", null, visibility));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
    }

    private static async Task<ChannelResponse> CreateChannelAsync(HttpClient client, Guid communityId, string name, bool membersCanPost = false)
    {
        using var response = await client.PostAsJsonAsync(Channels(communityId), new CreateChannelRequest(name, membersCanPost));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<ChannelResponse>()).ShouldNotBeNull();
    }

    [Fact]
    public async Task New_community_has_the_default_channel()
    {
        using var owner = factory.CreateNewUserClient();
        var community = await CreateCommunityAsync(owner);

        var channels = await owner.GetFromJsonAsync<List<ChannelResponse>>(Channels(community.Id));

        var general = channels.ShouldNotBeNull().ShouldHaveSingleItem();
        general.Name.ShouldBe(ChannelNames.Default);
        general.IsDefault.ShouldBeTrue();
        general.Id.ShouldBe(community.DefaultChannelId.ShouldNotBeNull());
    }

    [Fact]
    public async Task Owner_creates_renames_reorders_and_archives_channels()
    {
        using var owner = factory.CreateNewUserClient();
        var community = await CreateCommunityAsync(owner);
        var general = community.DefaultChannelId.ShouldNotBeNull();

        var news = await CreateChannelAsync(owner, community.Id, "News");
        using var duplicate = await owner.PostAsJsonAsync(Channels(community.Id), new CreateChannelRequest("news", false));
        using var rename = await owner.PutAsJsonAsync(Channels(community.Id, $"/{news.Id}"), new UpdateChannelRequest("Releases", true));
        using var reorder = await owner.PutAsJsonAsync(Channels(community.Id, "/order"), new ReorderChannelsRequest([news.Id, general]));
        using var badOrder = await owner.PutAsJsonAsync(Channels(community.Id, "/order"), new ReorderChannelsRequest([news.Id]));
        using var archive = await owner.PostAsync(Channels(community.Id, $"/{news.Id}/archive"), null);
        using var archiveDefault = await owner.PostAsync(Channels(community.Id, $"/{general}/archive"), null);

        news.SortOrder.ShouldBe(1);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        rename.StatusCode.ShouldBe(HttpStatusCode.OK);
        var renamed = (await rename.Content.ReadFromJsonAsync<ChannelResponse>()).ShouldNotBeNull();
        renamed.Name.ShouldBe("Releases");
        renamed.MembersCanPost.ShouldBeTrue();
        reorder.StatusCode.ShouldBe(HttpStatusCode.OK);
        badOrder.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        archive.StatusCode.ShouldBe(HttpStatusCode.OK);
        archiveDefault.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var channels = (await owner.GetFromJsonAsync<List<ChannelResponse>>(Channels(community.Id))).ShouldNotBeNull();
        channels.Select(c => c.Id).ShouldBe([news.Id, general]);
        channels[0].IsArchived.ShouldBeTrue();
    }

    [Fact]
    public async Task Members_read_channels_but_cannot_manage_them()
    {
        using var owner = factory.CreateNewUserClient();
        using var member = factory.CreateNewUserClient();
        var community = await CreateCommunityAsync(owner);
        (await member.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var general = community.DefaultChannelId.ShouldNotBeNull();

        using var list = await member.GetAsync(Channels(community.Id));
        using var create = await member.PostAsJsonAsync(Channels(community.Id), new CreateChannelRequest("Mine", true));
        using var update = await member.PutAsJsonAsync(Channels(community.Id, $"/{general}"), new UpdateChannelRequest("Hijack", true));

        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        create.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        update.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Channel_of_another_community_is_not_found()
    {
        using var owner = factory.CreateNewUserClient();
        var first = await CreateCommunityAsync(owner);
        var second = await CreateCommunityAsync(owner);

        using var response = await owner.PutAsJsonAsync(
            Channels(first.Id, $"/{second.DefaultChannelId}"), new UpdateChannelRequest("Moved", false));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Outsiders_cannot_list_channels_of_a_private_community()
    {
        using var owner = factory.CreateNewUserClient();
        using var outsider = factory.CreateNewUserClient();
        var community = await CreateCommunityAsync(owner, CommunityVisibilities.Private);

        using var response = await outsider.GetAsync(Channels(community.Id));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
