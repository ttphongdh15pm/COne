using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Posts;

namespace COne.Api.IntegrationTests;

/// <summary>Emoji reactions on posts and comments (CT-071).</summary>
[Trait("Category", "Integration")]
public sealed class ReactionEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private sealed record Setup(HttpClient Owner, HttpClient Member, HttpClient Outsider, CommunityResponse Community, PostResponse Post) : IDisposable
    {
        public Uri Posts(string suffix = "") => Url($"/api/communities/{Community.Id}/posts{suffix}");

        public Uri Reactions => Posts($"/{Post.Id}/reactions");

        public void Dispose()
        {
            Owner.Dispose();
            Member.Dispose();
            Outsider.Dispose();
        }
    }

    private async Task<Setup> SetupAsync()
    {
        var owner = factory.CreateClientFor($"sub-{Guid.NewGuid():N}", $"lan-{Guid.NewGuid():N}@tma.com.vn", "Lan Pham");
        var member = factory.CreateClientFor($"sub-{Guid.NewGuid():N}", $"binh-{Guid.NewGuid():N}@tma.com.vn", "Binh Tran");
        var outsider = factory.CreateNewUserClient();
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("React", null, CommunityVisibilities.Public));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        (await member.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).EnsureSuccessStatusCode();
        using var draft = await owner.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/channels/{community.DefaultChannelId}/posts"), new CreatePostRequest("Party", "<p>Friday</p>"));
        var post = (await draft.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        (await owner.PostAsync(Url($"/api/communities/{community.Id}/posts/{post.Id}/publish"), null)).EnsureSuccessStatusCode();
        return new Setup(owner, member, outsider, community, post);
    }

    private static async Task<List<ReactionResponse>> ToggleAsync(HttpClient client, Uri url, string emoji)
    {
        using var response = await client.PostAsJsonAsync(url, new ToggleReactionRequest(emoji));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<List<ReactionResponse>>()).ShouldNotBeNull();
    }

    [Fact]
    public async Task Several_people_react_with_several_emoji_and_clicking_again_removes_one()
    {
        using var s = await SetupAsync();

        await ToggleAsync(s.Owner, s.Reactions, "👍");
        await ToggleAsync(s.Member, s.Reactions, "👍");
        var afterHeart = await ToggleAsync(s.Member, s.Reactions, "❤️");

        afterHeart.Select(r => (r.Emoji, r.Count, r.Mine)).ShouldBe([("👍", 2, true), ("❤️", 1, true)]);
        afterHeart[0].People.ShouldBe(["Binh Tran", "Lan Pham"]);

        var removed = await ToggleAsync(s.Member, s.Reactions, "👍");

        removed.Select(r => (r.Emoji, r.Count, r.Mine)).ShouldBe([("👍", 1, false), ("❤️", 1, true)]);
        removed[0].People.ShouldBe(["Lan Pham"]);
    }

    [Fact]
    public async Task Reactions_come_with_the_feed_and_the_post()
    {
        using var s = await SetupAsync();
        await ToggleAsync(s.Member, s.Reactions, "🎉");

        var feed = (await s.Owner.GetFromJsonAsync<PagedResponse<PostResponse>>(s.Posts())).ShouldNotBeNull().Items.ShouldHaveSingleItem();
        var single = (await s.Member.GetFromJsonAsync<PostResponse>(s.Posts($"/{s.Post.Id}"))).ShouldNotBeNull();

        feed.CanReact.ShouldBeTrue();
        feed.Reactions.ShouldNotBeNull().ShouldHaveSingleItem().ShouldBe(new ReactionResponse("🎉", 1, false, ["Binh Tran"]), new ReactionComparer());
        single.Reactions.ShouldNotBeNull().ShouldHaveSingleItem().Mine.ShouldBeTrue();
    }

    [Fact]
    public async Task Comments_get_their_own_reactions()
    {
        using var s = await SetupAsync();
        using var created = await s.Member.PostAsJsonAsync(s.Posts($"/{s.Post.Id}/comments"), new CreateCommentRequest("<p>Count me in</p>"));
        var comment = (await created.Content.ReadFromJsonAsync<CommentListResponse>()).ShouldNotBeNull().Comments.ShouldHaveSingleItem();

        await ToggleAsync(s.Owner, s.Posts($"/{s.Post.Id}/comments/{comment.Id}/reactions"), "😂");

        var list = (await s.Member.GetFromJsonAsync<CommentListResponse>(s.Posts($"/{s.Post.Id}/comments"))).ShouldNotBeNull();
        list.CanReact.ShouldBeTrue();
        list.Comments[0].Reactions.ShouldNotBeNull().ShouldHaveSingleItem().Emoji.ShouldBe("😂");
        (await s.Owner.GetFromJsonAsync<PostResponse>(s.Posts($"/{s.Post.Id}"))).ShouldNotBeNull().Reactions.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("nice")]
    [InlineData("👍👍")]
    [InlineData("")]
    public async Task Only_single_emoji_are_accepted(string emoji)
    {
        using var s = await SetupAsync();

        (await s.Member.PostAsJsonAsync(s.Reactions, new ToggleReactionRequest(emoji))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Outsiders_cannot_react_and_one_person_has_at_most_twenty_emoji()
    {
        using var s = await SetupAsync();

        (await s.Outsider.PostAsJsonAsync(s.Reactions, new ToggleReactionRequest("👍"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var emoji = new[] { "😀", "😃", "😄", "😁", "😆", "😅", "🤣", "😂", "🙂", "🙃", "😉", "😊", "😇", "🥰", "😍", "🤩", "😘", "😗", "😚", "😙" };
        foreach (var e in emoji)
        {
            await ToggleAsync(s.Member, s.Reactions, e);
        }

        (await s.Member.PostAsJsonAsync(s.Reactions, new ToggleReactionRequest("👍"))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ToggleAsync(s.Member, s.Reactions, "😀")).Count.ShouldBe(19);
    }

    private sealed class ReactionComparer : IEqualityComparer<ReactionResponse>
    {
        public bool Equals(ReactionResponse? x, ReactionResponse? y) =>
            x is not null && y is not null && x.Emoji == y.Emoji && x.Count == y.Count && x.Mine == y.Mine && x.People.SequenceEqual(y.People);

        public int GetHashCode(ReactionResponse obj) => obj.Emoji.GetHashCode(StringComparison.Ordinal);
    }
}
