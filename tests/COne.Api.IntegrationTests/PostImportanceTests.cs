using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Posts;

namespace COne.Api.IntegrationTests;

/// <summary>Important and urgent announcements (CT-033, FR-26).</summary>
[Trait("Category", "Integration")]
public sealed class PostImportanceTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private sealed record Setup(HttpClient Owner, HttpClient Member, CommunityResponse Community, Guid Open) : IDisposable
    {
        public Uri Posts(string suffix = "") => Url($"/api/communities/{Community.Id}/posts{suffix}");

        public Uri ChannelPosts(Guid? channelId = null) => Url($"/api/communities/{Community.Id}/channels/{channelId ?? Community.DefaultChannelId}/posts");

        public void Dispose()
        {
            Owner.Dispose();
            Member.Dispose();
        }
    }

    private async Task<Setup> SetupAsync()
    {
        var owner = factory.CreateNewUserClient();
        var member = factory.CreateNewUserClient();
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Levels", null, CommunityVisibilities.Public));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        (await member.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var channel = await owner.PostAsJsonAsync(Url($"/api/communities/{community.Id}/channels"), new CreateChannelRequest("Open", MembersCanPost: true));
        var open = (await channel.Content.ReadFromJsonAsync<ChannelResponse>()).ShouldNotBeNull();
        return new Setup(owner, member, community, open.Id);
    }

    private static async Task<PostResponse> PublishAsync(Setup s, string title, string importance, bool pin = false)
    {
        using var created = await s.Owner.PostAsJsonAsync(s.ChannelPosts(), new CreatePostRequest(title, "<p>x</p>", Importance: importance));
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var draft = (await created.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        (await s.Owner.PostAsync(s.Posts($"/{draft.Id}/publish"), null)).EnsureSuccessStatusCode();
        if (pin)
        {
            (await s.Owner.PostAsync(s.Posts($"/{draft.Id}/pin"), null)).EnsureSuccessStatusCode();
        }

        return draft;
    }

    [Fact]
    public async Task Urgent_posts_always_ask_for_read_confirmation()
    {
        using var s = await SetupAsync();

        using var created = await s.Owner.PostAsJsonAsync(
            s.ChannelPosts(), new CreatePostRequest("Fire drill", "<p>Now</p>", RequiresReadConfirmation: false, Importance: PostImportances.Urgent));
        var post = (await created.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        using var turnedOff = await s.Owner.PutAsJsonAsync(s.Posts($"/{post.Id}"), new UpdatePostRequest(post.Title, post.BodyHtml, RequiresReadConfirmation: false));

        post.Importance.ShouldBe(PostImportances.Urgent);
        post.RequiresReadConfirmation.ShouldBeTrue();
        (await turnedOff.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull().RequiresReadConfirmation.ShouldBeTrue();
    }

    [Fact]
    public async Task Members_may_mark_important_but_not_urgent()
    {
        using var s = await SetupAsync();

        using var important = await s.Member.PostAsJsonAsync(s.ChannelPosts(s.Open), new CreatePostRequest("Lunch", null, Importance: PostImportances.Important));
        using var urgent = await s.Member.PostAsJsonAsync(s.ChannelPosts(s.Open), new CreatePostRequest("Panic", null, Importance: PostImportances.Urgent));
        var draft = (await important.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        using var raised = await s.Member.PutAsJsonAsync(s.Posts($"/{draft.Id}"), new UpdatePostRequest("Lunch", null, Importance: PostImportances.Urgent));

        important.StatusCode.ShouldBe(HttpStatusCode.Created);
        draft.Importance.ShouldBe(PostImportances.Important);
        urgent.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        raised.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Owners_change_the_level_while_editing()
    {
        using var s = await SetupAsync();
        var post = await PublishAsync(s, "Menu", PostImportances.Normal);

        using var edited = await s.Owner.PutAsJsonAsync(s.Posts($"/{post.Id}"), new UpdatePostRequest(post.Title, post.BodyHtml, Importance: PostImportances.Urgent));

        var updated = (await edited.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        updated.Importance.ShouldBe(PostImportances.Urgent);
        updated.RequiresReadConfirmation.ShouldBeTrue();
    }

    [Fact]
    public async Task Unknown_levels_are_rejected()
    {
        using var s = await SetupAsync();

        using var response = await s.Owner.PostAsJsonAsync(s.ChannelPosts(), new CreatePostRequest("Odd", null, Importance: "Critical"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Feed_shows_pinned_then_urgent_then_important_then_the_rest()
    {
        using var s = await SetupAsync();
        await PublishAsync(s, "Old urgent", PostImportances.Urgent);
        await PublishAsync(s, "Pinned", PostImportances.Normal, pin: true);
        await PublishAsync(s, "Important", PostImportances.Important);
        await PublishAsync(s, "New urgent", PostImportances.Urgent);
        await PublishAsync(s, "Newest normal", PostImportances.Normal);

        var feed = (await s.Member.GetFromJsonAsync<PagedResponse<PostResponse>>(s.Posts())).ShouldNotBeNull();

        feed.Items.Select(p => p.Title).ShouldBe(["Pinned", "New urgent", "Old urgent", "Important", "Newest normal"]);
    }

    private static async Task<int> UnreadAsync(HttpClient client, Setup s) =>
        (await client.GetFromJsonAsync<UnreadCountResponse>(s.Posts("/important/unread"))).ShouldNotBeNull().Count;

    [Fact]
    public async Task The_important_filter_keeps_important_and_urgent_posts()
    {
        using var s = await SetupAsync();
        await PublishAsync(s, "Normal", PostImportances.Normal);
        await PublishAsync(s, "Important", PostImportances.Important);
        await PublishAsync(s, "Urgent", PostImportances.Urgent);

        var community = (await s.Member.GetFromJsonAsync<PagedResponse<PostResponse>>(s.Posts("?important=true"))).ShouldNotBeNull();
        var channel = (await s.Member.GetFromJsonAsync<PagedResponse<PostResponse>>(new Uri($"{s.ChannelPosts()}?important=true", UriKind.Relative))).ShouldNotBeNull();
        var all = (await s.Member.GetFromJsonAsync<PagedResponse<PostResponse>>(s.Posts())).ShouldNotBeNull();

        community.Items.Select(p => p.Title).ShouldBe(["Urgent", "Important"]);
        community.Total.ShouldBe(2);
        channel.Items.Select(p => p.Title).ShouldBe(["Urgent", "Important"]);
        all.Total.ShouldBe(3);
    }

    [Fact]
    public async Task Unread_counts_important_posts_until_they_are_opened_or_confirmed()
    {
        using var s = await SetupAsync();
        await PublishAsync(s, "Normal", PostImportances.Normal);
        var important = await PublishAsync(s, "Important", PostImportances.Important);
        var urgent = await PublishAsync(s, "Urgent", PostImportances.Urgent);

        (await UnreadAsync(s.Member, s)).ShouldBe(2);
        (await UnreadAsync(s.Owner, s)).ShouldBe(0);

        // Listing the feed is not reading.
        (await s.Member.GetAsync(s.Posts())).EnsureSuccessStatusCode();
        (await UnreadAsync(s.Member, s)).ShouldBe(2);

        (await s.Member.PostAsync(s.Posts($"/{important.Id}/view"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await UnreadAsync(s.Member, s)).ShouldBe(1);
        (await s.Member.PostAsync(s.Posts($"/{urgent.Id}/confirm"), null)).EnsureSuccessStatusCode();
        (await UnreadAsync(s.Member, s)).ShouldBe(0);
    }

    [Fact]
    public async Task Drafts_cannot_be_marked_as_viewed()
    {
        using var s = await SetupAsync();
        using var created = await s.Owner.PostAsJsonAsync(s.ChannelPosts(), new CreatePostRequest("Draft", null, Importance: PostImportances.Important));
        var draft = (await created.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();

        (await s.Member.PostAsync(s.Posts($"/{draft.Id}/view"), null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
