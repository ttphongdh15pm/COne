using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using COne.Contracts.Users;

namespace COne.Api.IntegrationTests;

/// <summary>Personal bookmarks (CT-072, FR-55).</summary>
[Trait("Category", "Integration")]
public sealed class BookmarkEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Uri Mine = new("/api/me/bookmarks", UriKind.Relative);

    private static Uri Url(string path) => new(path, UriKind.Relative);

    private sealed record Setup(HttpClient Owner, HttpClient Member, HttpClient Other, CommunityResponse Community) : IDisposable
    {
        public Uri Posts(string suffix = "") => Url($"/api/communities/{Community.Id}/posts{suffix}");

        public Uri Bookmark(Guid postId) => Posts($"/{postId}/bookmark");

        public void Dispose()
        {
            Owner.Dispose();
            Member.Dispose();
            Other.Dispose();
        }
    }

    private async Task<Setup> SetupAsync()
    {
        var owner = factory.CreateNewUserClient();
        var member = factory.CreateNewUserClient();
        var other = factory.CreateNewUserClient();
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Saved stuff", null, CommunityVisibilities.Public));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        foreach (var client in new[] { member, other })
        {
            (await client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).EnsureSuccessStatusCode();
        }

        return new Setup(owner, member, other, community);
    }

    private static async Task<PostResponse> PublishAsync(Setup s, string title, bool publish = true)
    {
        using var draft = await s.Owner.PostAsJsonAsync(
            Url($"/api/communities/{s.Community.Id}/channels/{s.Community.DefaultChannelId}/posts"), new CreatePostRequest(title, "<p>x</p>"));
        var post = (await draft.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        if (publish)
        {
            (await s.Owner.PostAsync(s.Posts($"/{post.Id}/publish"), null)).EnsureSuccessStatusCode();
        }

        return post;
    }

    private static async Task<PagedResponse<SavedItemResponse>> ListAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<PagedResponse<SavedItemResponse>>(new Uri(Mine + query, UriKind.Relative))).ShouldNotBeNull();

    [Fact]
    public async Task Saved_posts_are_listed_newest_first_and_marked_in_the_feed()
    {
        using var s = await SetupAsync();
        var holidays = await PublishAsync(s, "Holiday schedule");
        var parking = await PublishAsync(s, "Parking rules");

        (await s.Member.PutAsync(s.Bookmark(holidays.Id), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await s.Member.PutAsync(s.Bookmark(parking.Id), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await s.Member.PutAsync(s.Bookmark(parking.Id), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var list = await ListAsync(s.Member);
        list.Items.Select(i => i.Title).ShouldBe(["Parking rules", "Holiday schedule"]);
        list.Items.ShouldAllBe(i => i.Type == BookmarkTypes.Post && i.CommunityName == "Saved stuff");
        var feed = (await s.Member.GetFromJsonAsync<PagedResponse<PostResponse>>(s.Posts())).ShouldNotBeNull();
        feed.Items.ShouldAllBe(p => p.SavedByMe);
        (await s.Owner.GetFromJsonAsync<PagedResponse<PostResponse>>(s.Posts())).ShouldNotBeNull().Items.ShouldAllBe(p => !p.SavedByMe);
    }

    [Fact]
    public async Task Bookmarks_are_private()
    {
        using var s = await SetupAsync();
        var post = await PublishAsync(s, "Secret plans");
        (await s.Member.PutAsync(s.Bookmark(post.Id), null)).EnsureSuccessStatusCode();

        (await ListAsync(s.Other)).Total.ShouldBe(0);
        (await ListAsync(s.Owner)).Total.ShouldBe(0);
    }

    [Fact]
    public async Task Search_matches_part_of_the_title()
    {
        using var s = await SetupAsync();
        foreach (var title in new[] { "Holiday schedule", "Parking rules", "Office holiday party" })
        {
            var post = await PublishAsync(s, title);
            (await s.Member.PutAsync(s.Bookmark(post.Id), null)).EnsureSuccessStatusCode();
        }

        var found = await ListAsync(s.Member, "?search=HOLIDAY");

        found.Items.Select(i => i.Title).ShouldBe(["Office holiday party", "Holiday schedule"]);
        (await ListAsync(s.Member, "?search=100%25")).Total.ShouldBe(0);
        (await ListAsync(s.Member, "?type=Post")).Total.ShouldBe(3);
        (await s.Member.GetAsync(new Uri(Mine + "?type=Nonsense", UriKind.Relative))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Removing_deleting_or_leaving_takes_items_off_the_list()
    {
        using var s = await SetupAsync();
        var kept = await PublishAsync(s, "Kept");
        var unsaved = await PublishAsync(s, "Unsaved");
        var deleted = await PublishAsync(s, "Deleted");
        foreach (var post in new[] { kept, unsaved, deleted })
        {
            (await s.Member.PutAsync(s.Bookmark(post.Id), null)).EnsureSuccessStatusCode();
        }

        (await s.Member.DeleteAsync(s.Bookmark(unsaved.Id))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await s.Owner.DeleteAsync(s.Posts($"/{deleted.Id}"))).EnsureSuccessStatusCode();

        (await ListAsync(s.Member)).Items.Select(i => i.Title).ShouldBe(["Kept"]);

        (await s.Member.PostAsync(Url($"/api/communities/{s.Community.Id}/leave"), null)).EnsureSuccessStatusCode();
        (await ListAsync(s.Member)).Total.ShouldBe(0);
    }

    [Fact]
    public async Task Drafts_and_other_communities_cannot_be_saved()
    {
        using var s = await SetupAsync();
        var draft = await PublishAsync(s, "Not yet", publish: false);
        var outsider = factory.CreateNewUserClient();
        var post = await PublishAsync(s, "Members only");

        (await s.Member.PutAsync(s.Bookmark(draft.Id), null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await outsider.PutAsync(s.Bookmark(post.Id), null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
