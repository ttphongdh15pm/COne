using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using COne.Contracts.Users;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace COne.Api.IntegrationTests;

/// <summary>Comments, replies, mentions and moderation (CT-070, FR-50).</summary>
[Trait("Category", "Integration")]
public sealed class CommentEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private sealed record Setup(HttpClient Owner, HttpClient Member, HttpClient Moderator, HttpClient Outsider, CommunityResponse Community, PostResponse Post,
        Guid OwnerId, Guid MemberId, Guid OutsiderId) : IDisposable
    {
        public Uri Comments(string suffix = "") => Url($"/api/communities/{Community.Id}/posts/{Post.Id}/comments{suffix}");

        public void Dispose()
        {
            Owner.Dispose();
            Member.Dispose();
            Moderator.Dispose();
            Outsider.Dispose();
        }
    }

    private static async Task<Guid> MeAsync(HttpClient client) => (await client.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull().Id;

    private async Task<Setup> SetupAsync()
    {
        var owner = factory.CreateNewUserClient();
        var member = factory.CreateClientFor($"sub-{Guid.NewGuid():N}", $"binh-{Guid.NewGuid():N}@tma.com.vn", "Binh Tran");
        var moderator = factory.CreateNewUserClient();
        var outsider = factory.CreateNewUserClient();
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Talk", null, CommunityVisibilities.Public));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        foreach (var client in new[] { member, moderator })
        {
            (await client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).EnsureSuccessStatusCode();
        }

        var moderatorId = await MeAsync(moderator);
        (await owner.PutAsJsonAsync(Url($"/api/communities/{community.Id}/members/{moderatorId}/role"), new ChangeRoleRequest(MembershipRoles.Moderator, null)))
            .EnsureSuccessStatusCode();
        using var draft = await owner.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/channels/{community.DefaultChannelId}/posts"), new CreatePostRequest("Party", "<p>Friday</p>"));
        var post = (await draft.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        (await owner.PostAsync(Url($"/api/communities/{community.Id}/posts/{post.Id}/publish"), null)).EnsureSuccessStatusCode();
        return new Setup(owner, member, moderator, outsider, community, post, await MeAsync(owner), await MeAsync(member), await MeAsync(outsider));
    }

    private static async Task<CommentListResponse> PostCommentAsync(HttpClient client, Setup s, string html, Guid? parentId = null)
    {
        using var response = await client.PostAsJsonAsync(s.Comments(), new CreateCommentRequest(html, parentId));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CommentListResponse>()).ShouldNotBeNull();
    }

    [Fact]
    public async Task Comments_have_one_level_of_replies()
    {
        using var s = await SetupAsync();

        var first = (await PostCommentAsync(s.Member, s, "<p>See you <b>there</b><script>x</script></p>")).Comments.ShouldHaveSingleItem();
        var afterReply = await PostCommentAsync(s.Owner, s, "<p>Great</p>", first.Id);
        var reply = afterReply.Comments.ShouldHaveSingleItem().Replies.ShouldHaveSingleItem();
        var deep = await PostCommentAsync(s.Member, s, "<p>Reply to a reply</p>", reply.Id);

        first.BodyHtml.ShouldBe("<p>See you <b>there</b></p>");
        first.AuthorName.ShouldBe("Binh Tran");
        var thread = deep.Comments.ShouldHaveSingleItem();
        thread.Replies.Count.ShouldBe(2);
        thread.Replies.ShouldAllBe(r => r.ParentId == first.Id && r.Replies.Count == 0);
        deep.Count.ShouldBe(3);
    }

    [Fact]
    public async Task Empty_comments_and_outsiders_are_refused()
    {
        using var s = await SetupAsync();

        (await s.Member.PostAsJsonAsync(s.Comments(), new CreateCommentRequest("<p> </p>"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await s.Outsider.PostAsJsonAsync(s.Comments(), new CreateCommentRequest("<p>Hi</p>"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Mentioned_members_are_notified_and_names_cannot_be_faked()
    {
        using var s = await SetupAsync();
        var html = $"<p>Hi <span class=\"mention\" data-user-id=\"{s.MemberId}\">@Someone Else</span> and "
                   + $"<span class=\"mention\" data-user-id=\"{s.OutsiderId}\">@Outsider</span> and <span class=\"mention\" data-user-id=\"{s.OwnerId}\">@me</span></p>";

        var comment = (await PostCommentAsync(s.Owner, s, html)).Comments.ShouldHaveSingleItem();

        comment.BodyHtml.ShouldContain($"data-user-id=\"{s.MemberId}\">@Binh Tran</span>");
        comment.BodyHtml.ShouldNotContain(s.OutsiderId.ToString());
        comment.BodyHtml.ShouldContain("@Outsider");
        (await factory.CountNotificationsAsync(s.MemberId, "comment.mention")).ShouldBe(1);
        (await factory.CountNotificationsAsync(s.OutsiderId, "comment.mention")).ShouldBe(0);
        (await factory.CountNotificationsAsync(s.OwnerId, "comment.mention")).ShouldBe(0);

        // Editing keeps the mention; it is not notified twice.
        using var edit = await s.Owner.PutAsJsonAsync(s.Comments($"/{comment.Id}"), new UpdateCommentRequest(comment.BodyHtml + "<p>!</p>"));
        edit.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.CountNotificationsAsync(s.MemberId, "comment.mention")).ShouldBe(1);
    }

    [Fact]
    public async Task Authors_edit_and_delete_their_own_comments_only()
    {
        using var s = await SetupAsync();
        var comment = (await PostCommentAsync(s.Member, s, "<p>Typo</p>")).Comments.ShouldHaveSingleItem();
        comment.CanEdit.ShouldBeTrue();

        using var edited = await s.Member.PutAsJsonAsync(s.Comments($"/{comment.Id}"), new UpdateCommentRequest("<p>Fixed</p>"));
        var fixedComment = (await edited.Content.ReadFromJsonAsync<CommentListResponse>()).ShouldNotBeNull().Comments.ShouldHaveSingleItem();

        fixedComment.BodyHtml.ShouldBe("<p>Fixed</p>");
        fixedComment.EditedAt.ShouldNotBeNull();
        (await s.Owner.PutAsJsonAsync(s.Comments($"/{comment.Id}"), new UpdateCommentRequest("<p>Not yours</p>"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await s.Owner.GetFromJsonAsync<CommentListResponse>(s.Comments())).ShouldNotBeNull().Comments[0].CanEdit.ShouldBeFalse();

        (await s.Member.DeleteAsync(s.Comments($"/{comment.Id}"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await s.Member.GetFromJsonAsync<CommentListResponse>(s.Comments())).ShouldNotBeNull().Comments.ShouldBeEmpty();
    }

    [Fact]
    public async Task Moderators_delete_any_comment_and_a_thread_with_replies_keeps_a_placeholder()
    {
        using var s = await SetupAsync();
        var first = (await PostCommentAsync(s.Member, s, "<p>Rude</p>")).Comments.ShouldHaveSingleItem();
        await PostCommentAsync(s.Owner, s, "<p>Please be kind</p>", first.Id);
        var other = (await PostCommentAsync(s.Owner, s, "<p>Owner note</p>")).Comments[1];

        (await s.Member.DeleteAsync(s.Comments($"/{other.Id}"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await s.Moderator.DeleteAsync(s.Comments($"/{first.Id}"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var list = (await s.Member.GetFromJsonAsync<CommentListResponse>(s.Comments())).ShouldNotBeNull();
        var placeholder = list.Comments[0];
        placeholder.IsDeleted.ShouldBeTrue();
        placeholder.BodyHtml.ShouldBeEmpty();
        placeholder.CanDelete.ShouldBeFalse();
        placeholder.Replies.ShouldHaveSingleItem().BodyHtml.ShouldBe("<p>Please be kind</p>");
        list.Count.ShouldBe(2);
    }

    [Fact]
    public async Task The_author_turns_comments_off_and_on()
    {
        using var s = await SetupAsync();
        await PostCommentAsync(s.Member, s, "<p>Before</p>");

        (await s.Member.PutAsJsonAsync(s.Comments("/settings"), new SetCommentsEnabledRequest(false))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var off = await s.Owner.PutAsJsonAsync(s.Comments("/settings"), new SetCommentsEnabledRequest(false));
        var list = (await off.Content.ReadFromJsonAsync<CommentListResponse>()).ShouldNotBeNull();

        list.CommentsEnabled.ShouldBeFalse();
        list.Comments.Count.ShouldBe(1);
        (await s.Member.GetFromJsonAsync<CommentListResponse>(s.Comments())).ShouldNotBeNull().CanComment.ShouldBeFalse();
        (await s.Member.PostAsJsonAsync(s.Comments(), new CreateCommentRequest("<p>After</p>"))).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await s.Owner.PutAsJsonAsync(s.Comments("/settings"), new SetCommentsEnabledRequest(true))).EnsureSuccessStatusCode();
        await PostCommentAsync(s.Member, s, "<p>Again</p>");
    }

    [Fact]
    public async Task New_comments_reach_readers_in_realtime()
    {
        using var s = await SetupAsync();
        var token = TestTokens.Create($"sub-{Guid.NewGuid():N}", $"live-{Guid.NewGuid():N}@tma.com.vn", "Live Reader");
        using var reader = factory.CreateClient();
        reader.DefaultRequestHeaders.Authorization = new("Bearer", token);
        (await reader.PostAsync(Url($"/api/communities/{s.Community.Id}/join"), null)).EnsureSuccessStatusCode();
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, FeedHubContract.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
        var received = new TaskCompletionSource<FeedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<FeedEvent>(FeedHubContract.PostEvent, e => received.TrySetResult(e));
        await connection.StartAsync();
        await connection.InvokeAsync(FeedHubContract.JoinCommunity, s.Community.Id);

        await PostCommentAsync(s.Member, s, "<p>Live</p>");

        var feedEvent = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        feedEvent.Kind.ShouldBe(FeedEventKinds.Comments);
        feedEvent.PostId.ShouldBe(s.Post.Id);
    }
}
