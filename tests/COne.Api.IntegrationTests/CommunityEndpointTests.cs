using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Communities;

namespace COne.Api.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class CommunityEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Communities = new("/api/communities", UriKind.Relative);

    private static async Task<CommunityResponse> CreateAsync(HttpClient client, string name, string visibility = CommunityVisibilities.Private)
    {
        using var response = await client.PostAsJsonAsync(Communities, new CreateCommunityRequest(name, "About " + name, visibility));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var community = await response.Content.ReadFromJsonAsync<CommunityResponse>();
        community.ShouldNotBeNull();
        return community;
    }

    private static Uri Url(Guid id, string suffix = "") => new($"/api/communities/{id}{suffix}", UriKind.Relative);

    [Fact]
    public async Task Creator_becomes_owner_and_gets_a_default_channel()
    {
        using var owner = factory.CreateNewUserClient();

        var created = await CreateAsync(owner, "Platform Team");
        var fetched = await owner.GetFromJsonAsync<CommunityResponse>(Url(created.Id));

        created.MyRole.ShouldBe("Owner");
        created.DefaultChannelId.ShouldNotBeNull();
        created.Slug.ShouldStartWith("platform-team");
        fetched.ShouldNotBeNull();
        fetched.MyRole.ShouldBe("Owner");
        fetched.Visibility.ShouldBe(CommunityVisibilities.Private);
    }

    [Fact]
    public async Task Same_name_gets_a_unique_slug()
    {
        using var owner = factory.CreateNewUserClient();
        var name = $"Duplicate {Guid.NewGuid():N}";

        var first = await CreateAsync(owner, name);
        var second = await CreateAsync(owner, name);

        second.Slug.ShouldNotBe(first.Slug);
        second.Slug.ShouldBe(first.Slug + "-2");
    }

    [Fact]
    public async Task Only_the_owner_edits_and_archives()
    {
        using var owner = factory.CreateNewUserClient();
        using var member = factory.CreateNewUserClient();
        var community = await CreateAsync(owner, "Public Club", CommunityVisibilities.Public);
        (await member.PostAsync(Url(community.Id, "/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var memberEdit = await member.PutAsJsonAsync(Url(community.Id), new UpdateCommunityRequest("Hijacked", null, CommunityVisibilities.Public));
        using var ownerEdit = await owner.PutAsJsonAsync(Url(community.Id), new UpdateCommunityRequest("Public Club 2", "New", CommunityVisibilities.Private));
        using var memberArchive = await member.PostAsync(Url(community.Id, "/archive"), null);
        using var ownerArchive = await owner.PostAsync(Url(community.Id, "/archive"), null);

        memberEdit.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ownerEdit.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ownerEdit.Content.ReadFromJsonAsync<CommunityResponse>())?.Name.ShouldBe("Public Club 2");
        memberArchive.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ownerArchive.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ownerArchive.Content.ReadFromJsonAsync<CommunityResponse>())?.IsArchived.ShouldBeTrue();
    }

    [Fact]
    public async Task Directory_shows_public_and_private_but_hides_invite_only_from_outsiders()
    {
        using var owner = factory.CreateNewUserClient();
        using var outsider = factory.CreateNewUserClient();
        var tag = Guid.NewGuid().ToString("N");
        var publicOne = await CreateAsync(owner, $"Public {tag}", CommunityVisibilities.Public);
        var privateOne = await CreateAsync(owner, $"Private {tag}", CommunityVisibilities.Private);
        var hidden = await CreateAsync(owner, $"Hidden {tag}", CommunityVisibilities.InviteOnly);

        var directory = await outsider.GetFromJsonAsync<List<CommunityResponse>>(Communities);

        directory.ShouldNotBeNull();
        directory.Select(c => c.Id).ShouldContain(publicOne.Id);
        directory.Select(c => c.Id).ShouldContain(privateOne.Id);
        directory.Select(c => c.Id).ShouldNotContain(hidden.Id);
        directory.Single(c => c.Id == publicOne.Id).MyRole.ShouldBeNull();

        (await outsider.GetAsync(Url(publicOne.Id))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await outsider.GetAsync(Url(privateOne.Id))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await outsider.GetAsync(Url(hidden.Id))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Public_community_can_be_joined_once_private_cannot_be_joined_directly()
    {
        using var owner = factory.CreateNewUserClient();
        using var user = factory.CreateNewUserClient();
        var open = await CreateAsync(owner, "Open", CommunityVisibilities.Public);
        var closed = await CreateAsync(owner, "Closed", CommunityVisibilities.Private);

        using var join = await user.PostAsync(Url(open.Id, "/join"), null);
        using var joinAgain = await user.PostAsync(Url(open.Id, "/join"), null);
        using var joinPrivate = await user.PostAsync(Url(closed.Id, "/join"), null);

        join.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await join.Content.ReadFromJsonAsync<CommunityResponse>())?.MyRole.ShouldBe("Member");
        joinAgain.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        joinPrivate.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Regular_users_create_at_most_five_active_communities()
    {
        using var user = factory.CreateNewUserClient();
        var created = new List<CommunityResponse>();
        for (var i = 0; i < 5; i++)
        {
            created.Add(await CreateAsync(user, $"Limit {i}"));
        }

        using var sixth = await user.PostAsJsonAsync(Communities, new CreateCommunityRequest("Limit 5", null, CommunityVisibilities.Private));
        sixth.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await user.PostAsync(Url(created[0].Id, "/archive"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await CreateAsync(user, "After archive");
    }

    [Fact]
    public async Task System_admins_have_no_limit()
    {
        using var admin = factory.CreateNewUserClient("cone-admin");

        for (var i = 0; i < 6; i++)
        {
            await CreateAsync(admin, $"Admin {i}");
        }
    }

    [Theory]
    [InlineData("", CommunityVisibilities.Public)]
    [InlineData("Valid name", "Secret")]
    public async Task Invalid_input_is_rejected(string name, string visibility)
    {
        using var user = factory.CreateNewUserClient();

        using var response = await user.PostAsJsonAsync(Communities, new CreateCommunityRequest(name, null, visibility));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
