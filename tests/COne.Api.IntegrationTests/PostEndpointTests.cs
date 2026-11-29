using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Files;
using COne.Contracts.Posts;

namespace COne.Api.IntegrationTests;

/// <summary>Drafting, publishing and editing announcements (CT-030).</summary>
[Trait("Category", "Integration")]
public sealed class PostEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private sealed record Setup(HttpClient Owner, HttpClient Member, CommunityResponse Community, Guid General) : IDisposable
    {
        public void Dispose()
        {
            Owner.Dispose();
            Member.Dispose();
        }
    }

    private async Task<Setup> CommunityWithMemberAsync()
    {
        var owner = factory.CreateNewUserClient();
        var member = factory.CreateNewUserClient();
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Posts", null, CommunityVisibilities.Public));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        (await member.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return new Setup(owner, member, community, community.DefaultChannelId.ShouldNotBeNull());
    }

    private static Uri ChannelPosts(Setup s, Guid? channelId = null) => Url($"/api/communities/{s.Community.Id}/channels/{channelId ?? s.General}/posts");

    private static Uri Post(Setup s, Guid postId, string suffix = "") => Url($"/api/communities/{s.Community.Id}/posts/{postId}{suffix}");

    private static async Task<PostResponse> DraftAsync(HttpClient client, Setup s, string title = "Holiday schedule", string body = "<p>Office closed</p>", Guid? channelId = null)
    {
        using var response = await client.PostAsJsonAsync(ChannelPosts(s, channelId), new CreatePostRequest(title, body));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
    }

    private static async Task<PostResponse> PublishAsync(HttpClient client, Setup s, Guid postId)
    {
        using var response = await client.PostAsync(Post(s, postId, "/publish"), null);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
    }

    private static async Task<PagedResponse<PostResponse>> FeedAsync(HttpClient client, Setup s) =>
        (await client.GetFromJsonAsync<PagedResponse<PostResponse>>(Url($"/api/communities/{s.Community.Id}/posts"))).ShouldNotBeNull();

    [Fact]
    public async Task Drafts_are_private_until_published()
    {
        using var s = await CommunityWithMemberAsync();

        var draft = await DraftAsync(s.Owner, s, body: "<p>Office <b>closed</b></p><script>alert(1)</script>");

        draft.Status.ShouldBe(PostStatuses.Draft);
        draft.BodyHtml.ShouldBe("<p>Office <b>closed</b></p>");
        draft.CanEdit.ShouldBeTrue();
        (await FeedAsync(s.Member, s)).Items.ShouldBeEmpty();
        (await s.Member.GetAsync(Post(s, draft.Id))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await s.Owner.GetFromJsonAsync<List<PostResponse>>(Url($"/api/communities/{s.Community.Id}/posts/drafts"))).ShouldNotBeNull()
            .Select(p => p.Id).ShouldContain(draft.Id);

        var published = await PublishAsync(s.Owner, s, draft.Id);

        published.Status.ShouldBe(PostStatuses.Published);
        published.PublishedAt.ShouldNotBeNull();
        var feed = await FeedAsync(s.Member, s);
        feed.Items.ShouldHaveSingleItem().Id.ShouldBe(draft.Id);
        feed.Items[0].CanEdit.ShouldBeFalse();
        (await s.Member.GetFromJsonAsync<PagedResponse<PostResponse>>(ChannelPosts(s))).ShouldNotBeNull().Total.ShouldBe(1);
        (await s.Owner.PostAsync(Post(s, draft.Id, "/publish"), null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Members_post_only_where_the_channel_allows_it()
    {
        using var s = await CommunityWithMemberAsync();

        using var refused = await s.Member.PostAsJsonAsync(ChannelPosts(s), new CreatePostRequest("Hi", null));
        using var openChannel = await s.Owner.PostAsJsonAsync(
            Url($"/api/communities/{s.Community.Id}/channels"), new CreateChannelRequest("Open", MembersCanPost: true));
        var open = (await openChannel.Content.ReadFromJsonAsync<ChannelResponse>()).ShouldNotBeNull();
        var draft = await DraftAsync(s.Member, s, "From a member", channelId: open.Id);

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await PublishAsync(s.Member, s, draft.Id)).Status.ShouldBe(PostStatuses.Published);
    }

    [Fact]
    public async Task Archived_channels_take_no_posts()
    {
        using var s = await CommunityWithMemberAsync();
        using var created = await s.Owner.PostAsJsonAsync(Url($"/api/communities/{s.Community.Id}/channels"), new CreateChannelRequest("Old", false));
        var old = (await created.Content.ReadFromJsonAsync<ChannelResponse>()).ShouldNotBeNull();
        var draft = await DraftAsync(s.Owner, s, channelId: old.Id);
        (await s.Owner.PostAsync(Url($"/api/communities/{s.Community.Id}/channels/{old.Id}/archive"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var create = await s.Owner.PostAsJsonAsync(ChannelPosts(s, old.Id), new CreatePostRequest("Late", null));
        using var publish = await s.Owner.PostAsync(Post(s, draft.Id, "/publish"), null);

        create.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        publish.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Edits_after_publishing_are_marked()
    {
        using var s = await CommunityWithMemberAsync();
        var draft = await DraftAsync(s.Owner, s);

        using var autosave = await s.Owner.PutAsJsonAsync(Post(s, draft.Id), new UpdatePostRequest("Holiday schedule", "<p>Office closed Monday</p>"));
        (await autosave.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull().EditedAt.ShouldBeNull();
        await PublishAsync(s.Owner, s, draft.Id);
        using var edit = await s.Owner.PutAsJsonAsync(Post(s, draft.Id), new UpdatePostRequest("Holiday schedule (updated)", "<p>Office closed Monday</p>"));

        var edited = (await edit.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        edited.Title.ShouldBe("Holiday schedule (updated)");
        edited.EditedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Members_cannot_edit_or_delete_others_posts_but_moderators_can()
    {
        using var s = await CommunityWithMemberAsync();
        var post = await PublishAsync(s.Owner, s, (await DraftAsync(s.Owner, s)).Id);
        using var openChannel = await s.Owner.PostAsJsonAsync(Url($"/api/communities/{s.Community.Id}/channels"), new CreateChannelRequest("Open", true));
        var open = (await openChannel.Content.ReadFromJsonAsync<ChannelResponse>()).ShouldNotBeNull();
        var memberPost = await PublishAsync(s.Member, s, (await DraftAsync(s.Member, s, "Member news", channelId: open.Id)).Id);

        using var memberEdit = await s.Member.PutAsJsonAsync(Post(s, post.Id), new UpdatePostRequest("Hacked", null));
        using var memberDelete = await s.Member.DeleteAsync(Post(s, post.Id));
        using var ownerEdit = await s.Owner.PutAsJsonAsync(Post(s, memberPost.Id), new UpdatePostRequest("Member news (fixed typo)", null));
        using var ownerDelete = await s.Owner.DeleteAsync(Post(s, memberPost.Id));

        memberEdit.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        memberDelete.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ownerEdit.StatusCode.ShouldBe(HttpStatusCode.OK);
        ownerDelete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FeedAsync(s.Member, s)).Items.Select(p => p.Id).ShouldBe([post.Id]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_title_is_required(string title)
    {
        using var s = await CommunityWithMemberAsync();

        using var response = await s.Owner.PostAsJsonAsync(ChannelPosts(s), new CreatePostRequest(title, null));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Titles_longer_than_200_characters_are_refused()
    {
        using var s = await CommunityWithMemberAsync();

        using var response = await s.Owner.PostAsJsonAsync(ChannelPosts(s), new CreatePostRequest(new string('a', 201), null));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Attachments_are_uploaded_listed_and_limited_to_ten()
    {
        using var s = await CommunityWithMemberAsync();
        var draft = await DraftAsync(s.Owner, s);

        PostResponse? latest = null;
        for (var i = 1; i <= 10; i++)
        {
            latest = await UploadAttachmentAsync(s, draft.Id, $"Báo cáo {i}.txt", HttpStatusCode.OK);
        }

        latest.ShouldNotBeNull().Attachments.Count.ShouldBe(10);
        var first = latest.Attachments[0];
        first.FileName.ShouldBe("Báo cáo 1.txt");
        first.SizeBytes.ShouldBe(5);
        using var browser = new HttpClient();
        (await browser.GetStringAsync(new Uri(first.DownloadUrl.ShouldNotBeNull()))).ShouldBe("hello");

        await UploadAttachmentAsync(s, draft.Id, "eleven.txt", HttpStatusCode.Conflict);

        using var remove = await s.Owner.DeleteAsync(Post(s, draft.Id, $"/attachments/{first.Id}"));
        (await remove.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull().Attachments.Count.ShouldBe(9);
    }

    [Fact]
    public async Task Others_cannot_attach_files_to_a_post()
    {
        using var s = await CommunityWithMemberAsync();
        var post = await PublishAsync(s.Owner, s, (await DraftAsync(s.Owner, s)).Id);

        await UploadAttachmentAsync(s, post.Id, "intruder.txt", HttpStatusCode.Forbidden, s.Member);
    }

    [Fact]
    public async Task Cover_image_is_set_on_a_post()
    {
        using var s = await CommunityWithMemberAsync();
        var draft = await DraftAsync(s.Owner, s);
        using var start = await s.Owner.PostAsJsonAsync(Post(s, draft.Id, "/cover/uploads"), new StartUploadRequest("cover.png", "image/png", 4));
        var ticket = (await start.Content.ReadFromJsonAsync<UploadTicketResponse>()).ShouldNotBeNull();
        await PutAsync(ticket, [1, 2, 3, 4]);

        using var complete = await s.Owner.PostAsJsonAsync(Post(s, draft.Id, "/cover/uploads/complete"), new CompleteUploadRequest(ticket.Key, null, null));

        complete.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await complete.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull().CoverImageUrl.ShouldNotBeNull();
    }

    private async Task<PostResponse?> UploadAttachmentAsync(Setup s, Guid postId, string fileName, HttpStatusCode expected, HttpClient? client = null)
    {
        client ??= s.Owner;
        using var start = await client.PostAsJsonAsync(Post(s, postId, "/attachments/uploads"), new StartUploadRequest(fileName, "text/plain", 5));
        start.StatusCode.ShouldBe(HttpStatusCode.OK);
        var ticket = (await start.Content.ReadFromJsonAsync<UploadTicketResponse>()).ShouldNotBeNull();
        await PutAsync(ticket, "hello"u8.ToArray());

        using var complete = await client.PostAsJsonAsync(
            Post(s, postId, "/attachments/uploads/complete"), new CompleteUploadRequest(ticket.Key, null, null, fileName));
        complete.StatusCode.ShouldBe(expected);
        if (expected != HttpStatusCode.OK)
        {
            (await factory.FindStoredAsync(ticket.Key)).ShouldBeNull();
            return null;
        }

        return await complete.Content.ReadFromJsonAsync<PostResponse>();
    }

    private static async Task PutAsync(UploadTicketResponse ticket, byte[] bytes)
    {
        using var browser = new HttpClient();
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(ticket.ContentType);
        using var put = await browser.PutAsync(ticket.Url.ShouldNotBeNull(), content);
        put.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
