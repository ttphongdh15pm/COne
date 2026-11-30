using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using COne.Contracts.Users;
using COne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace COne.Api.IntegrationTests;

/// <summary>The home feed across communities (CT-035, FR-27).</summary>
[Trait("Category", "Integration")]
public sealed class HomeFeedTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private static async Task<Guid> MeAsync(HttpClient client) => (await client.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull().Id;

    private static async Task<CommunityResponse> CommunityAsync(HttpClient owner, string name, params HttpClient[] members)
    {
        // Names are unique across the shared database.
        using var created = await owner.PostAsJsonAsync(
            Url("/api/communities"), new CreateCommunityRequest($"{name} {Guid.NewGuid():N}", null, CommunityVisibilities.Public));
        created.EnsureSuccessStatusCode();
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        foreach (var member in members)
        {
            (await member.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).EnsureSuccessStatusCode();
        }

        return community;
    }

    private static async Task<PostResponse> PublishAsync(
        HttpClient author, CommunityResponse community, string title, string? importance = null, bool confirm = false)
    {
        using var draft = await author.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/channels/{community.DefaultChannelId}/posts"),
            new CreatePostRequest(title, $"<p>{title}</p>", confirm, importance));
        draft.EnsureSuccessStatusCode();
        var post = (await draft.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        (await author.PostAsync(Url($"/api/communities/{community.Id}/posts/{post.Id}/publish"), null)).EnsureSuccessStatusCode();
        return post;
    }

    private static async Task<PagedResponse<PostResponse>> HomeAsync(HttpClient client, bool important = false, string paging = "pageSize=50")
    {
        using var response = await client.GetAsync(Url($"/api/me/feed?{paging}{(important ? "&important=true" : string.Empty)}"));
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return (await response.Content.ReadFromJsonAsync<PagedResponse<PostResponse>>()).ShouldNotBeNull();
    }

    private static async Task<int> UnreadAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<UnreadCountResponse>(Url("/api/me/feed/important/unread"))).ShouldNotBeNull().Count;

    private async Task WithDbAsync(Func<AppDbContext, Task> change)
    {
        using var scope = factory.Services.CreateScope();
        await change(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    [Fact]
    public async Task Home_shows_published_unexpired_posts_of_every_community_the_user_actively_belongs_to()
    {
        // An admin owner: regular users may create five communities at most.
        using var owner = factory.CreateNewUserClient("cone-admin");
        using var reader = factory.CreateNewUserClient();
        var hr = await CommunityAsync(owner, "HR home", reader);
        var it = await CommunityAsync(owner, "IT home", reader);
        var left = await CommunityAsync(owner, "Left home", reader);
        var archived = await CommunityAsync(owner, "Archived home", reader);
        var guest = await CommunityAsync(owner, "Guest home", reader);
        var other = await CommunityAsync(owner, "Not joined home");

        var holiday = await PublishAsync(owner, hr, "Holiday schedule");
        var vpn = await PublishAsync(owner, it, "VPN maintenance", PostImportances.Important);

        // Everything left out is urgent, so the unread badge shows whether it counts them anyway.
        var expired = await PublishAsync(owner, it, "Old news", PostImportances.Urgent);
        var hidden = await PublishAsync(owner, it, "Hidden by moderators", PostImportances.Urgent);
        await PublishAsync(owner, left, "From a community I left", PostImportances.Urgent);
        await PublishAsync(owner, archived, "From an archived community", PostImportances.Urgent);
        await PublishAsync(owner, guest, "From an expired guest membership", PostImportances.Urgent);
        await PublishAsync(owner, other, "From a community I never joined", PostImportances.Urgent);
        using (var draft = await owner.PostAsJsonAsync(
                   Url($"/api/communities/{hr.Id}/channels/{hr.DefaultChannelId}/posts"), new CreatePostRequest("A draft", "<p>Draft</p>")))
        {
            draft.EnsureSuccessStatusCode();
        }

        (await reader.PostAsync(Url($"/api/communities/{left.Id}/leave"), null)).EnsureSuccessStatusCode();
        (await owner.PostAsync(Url($"/api/communities/{archived.Id}/archive"), null)).EnsureSuccessStatusCode();
        var readerId = await MeAsync(reader);
        var ownerId = await MeAsync(owner);
        await WithDbAsync(async db =>
        {
            var past = DateTimeOffset.UtcNow.AddHours(-1);
            await db.Posts.Where(p => p.Id == expired.Id).ExecuteUpdateAsync(u => u.SetProperty(p => p.ExpiresAt, past));
            await db.Posts.Where(p => p.Id == hidden.Id).ExecuteUpdateAsync(u => u.SetProperty(p => p.HiddenAt, past).SetProperty(p => p.HiddenBy, ownerId));
            await db.Memberships.Where(m => m.CommunityId == guest.Id && m.UserId == readerId).ExecuteUpdateAsync(u => u.SetProperty(m => m.ExpiresAt, past));
        });

        var feed = await HomeAsync(reader);

        feed.Items.Select(p => p.Title).ShouldBe(["VPN maintenance", "Holiday schedule"], ignoreOrder: true);
        feed.Total.ShouldBe(2);
        feed.Items.Single(p => p.Id == holiday.Id).CommunityName.ShouldBe(hr.Name);
        feed.Items.Single(p => p.Id == vpn.Id).CommunityName.ShouldBe(it.Name);
        feed.Items.Single(p => p.Id == vpn.Id).CommunityId.ShouldBe(it.Id);

        // The badge counts exactly the unread posts the Important filter shows.
        (await HomeAsync(reader, important: true)).Items.ShouldHaveSingleItem().Id.ShouldBe(vpn.Id);
        (await UnreadAsync(reader)).ShouldBe(1);

        // The author still sees their own hidden post here (CT-100); the archived community stays out even for its owner.
        var mine = await HomeAsync(owner);
        mine.Items.ShouldContain(p => p.Id == hidden.Id && p.IsHidden);
        mine.Items.ShouldNotContain(p => p.CommunityId == archived.Id);
    }

    [Fact]
    public async Task Home_orders_urgent_then_important_then_newest_across_communities_without_pinning()
    {
        using var owner = factory.CreateNewUserClient();
        using var reader = factory.CreateNewUserClient();
        var a = await CommunityAsync(owner, "Order A", reader);
        var b = await CommunityAsync(owner, "Order B", reader);

        var pinned = await PublishAsync(owner, a, "Pinned plain");
        (await owner.PostAsync(Url($"/api/communities/{a.Id}/posts/{pinned.Id}/pin"), null)).EnsureSuccessStatusCode();
        await PublishAsync(owner, b, "Important B", PostImportances.Important);
        await PublishAsync(owner, a, "Urgent A", PostImportances.Urgent);
        await PublishAsync(owner, a, "Important A newer", PostImportances.Important);
        await PublishAsync(owner, b, "Plain B newest");

        var feed = await HomeAsync(reader);

        feed.Items.Select(p => p.Title).ShouldBe(["Urgent A", "Important A newer", "Important B", "Plain B newest", "Pinned plain"]);
        feed.Items.Single(p => p.Id == pinned.Id).IsPinned.ShouldBeTrue();
    }

    [Fact]
    public async Task The_important_filter_and_the_unread_badge_cover_every_community()
    {
        using var owner = factory.CreateNewUserClient();
        using var reader = factory.CreateNewUserClient();
        var a = await CommunityAsync(owner, "Badge A", reader);
        var b = await CommunityAsync(owner, "Badge B", reader);
        var urgent = await PublishAsync(owner, a, "Urgent A", PostImportances.Urgent, confirm: true);
        await PublishAsync(owner, b, "Important B", PostImportances.Important);
        await PublishAsync(owner, b, "Plain B");

        (await HomeAsync(reader, important: true)).Items.Select(p => p.Title).ShouldBe(["Urgent A", "Important B"]);
        (await UnreadAsync(reader)).ShouldBe(2);
        (await UnreadAsync(owner)).ShouldBe(0); // One's own posts do not count.

        (await reader.PostAsync(Url($"/api/communities/{a.Id}/posts/{urgent.Id}/view"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await UnreadAsync(reader)).ShouldBe(1);
        var item = (await HomeAsync(reader)).Items.Single(p => p.Id == urgent.Id);
        item.RequiresReadConfirmation.ShouldBeTrue();
        item.ConfirmedByMe.ShouldBeFalse();
        item.CanReact.ShouldBeTrue();
        item.CanEdit.ShouldBeFalse();
    }

    [Fact]
    public async Task Home_needs_a_signed_in_user_and_pages()
    {
        using var anonymous = factory.CreateClient();
        (await anonymous.GetAsync(Url("/api/me/feed"))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var owner = factory.CreateNewUserClient();
        var community = await CommunityAsync(owner, "Paging home");
        for (var i = 0; i < 3; i++)
        {
            await PublishAsync(owner, community, $"Post {i}");
        }

        var page = await HomeAsync(owner, paging: "page=2&pageSize=2");
        page.Total.ShouldBe(3);
        page.Items.ShouldHaveSingleItem().Title.ShouldBe("Post 0");
    }
}
