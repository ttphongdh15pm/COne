using System.Net;
using System.Net.Http.Json;
using COne.Application.Moderation;
using COne.Contracts.Communities;
using COne.Contracts.Moderation;
using COne.Contracts.Posts;
using COne.Contracts.Users;
using COne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace COne.Api.IntegrationTests;

/// <summary>Reports and the moderators' queue (FR-80, CT-100).</summary>
[Trait("Category", "Integration")]
public sealed class ModerationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private sealed record Setup(
        HttpClient Author, HttpClient Reporter, HttpClient Bystander, HttpClient Moderator, Guid AuthorId, Guid ReporterId, Guid BystanderId,
        CommunityResponse Community, PostResponse Post) : IDisposable
    {
        public Guid CommunityId => Community.Id;

        public void Dispose()
        {
            Author.Dispose();
            Reporter.Dispose();
            Bystander.Dispose();
            Moderator.Dispose();
        }
    }

    private static async Task<Guid> MeAsync(HttpClient client) => (await client.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull().Id;

    private async Task<Setup> SetupAsync()
    {
        var owner = factory.CreateNewUserClient();
        var reporter = factory.CreateNewUserClient();
        var bystander = factory.CreateNewUserClient();
        var moderator = factory.CreateNewUserClient();
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Moderated", null, CommunityVisibilities.Public));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        foreach (var client in new[] { reporter, bystander, moderator })
        {
            (await client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).EnsureSuccessStatusCode();
        }

        (await owner.PutAsJsonAsync(
                Url($"/api/communities/{community.Id}/members/{await MeAsync(moderator)}/role"), new ChangeRoleRequest(MembershipRoles.Moderator, null)))
            .EnsureSuccessStatusCode();
        using var draft = await owner.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/channels/{community.DefaultChannelId}/posts"), new CreatePostRequest("Buy cheap watches", "<p>Spam</p>"));
        var post = (await draft.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        (await owner.PostAsync(Url($"/api/communities/{community.Id}/posts/{post.Id}/publish"), null)).EnsureSuccessStatusCode();
        return new Setup(owner, reporter, bystander, moderator, await MeAsync(owner), await MeAsync(reporter), await MeAsync(bystander), community, post);
    }

    private static Uri PostUrl(Setup s, string suffix = "") => Url($"/api/communities/{s.CommunityId}/posts/{s.Post.Id}{suffix}");

    private static async Task<HttpStatusCode> ReportAsync(HttpClient client, Setup s, string reason, string? note = null, Guid? commentId = null)
    {
        var path = commentId is { } id ? $"/comments/{id}/reports" : "/reports";
        using var response = await client.PostAsJsonAsync(PostUrl(s, path), new CreateReportRequest(reason, note));
        return response.StatusCode;
    }

    private static async Task<List<ReportQueueItemResponse>> QueueAsync(HttpClient moderator, Setup s) =>
        (await moderator.GetFromJsonAsync<List<ReportQueueItemResponse>>(Url($"/api/communities/{s.CommunityId}/reports"))).ShouldNotBeNull();

    private static async Task<HttpStatusCode> ResolveAsync(HttpClient client, Setup s, string action, string? warning = null, Guid? commentId = null)
    {
        using var response = await client.PostAsJsonAsync(
            Url($"/api/communities/{s.CommunityId}/reports/resolve"),
            new ResolveReportRequest(commentId is null ? ReportTargets.Post : ReportTargets.Comment, s.Post.Id, commentId, action, warning));
        return response.StatusCode;
    }

    private async Task<string?> NotificationContextAsync(Guid userId, string type)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Notifications
            .Where(n => n.UserId == userId && n.Type == type).Select(n => n.Context).FirstOrDefaultAsync();
    }

    [Fact]
    public async Task Members_report_with_a_reason_once_and_never_their_own_content()
    {
        using var s = await SetupAsync();
        using var outsider = factory.CreateNewUserClient();

        (await ReportAsync(s.Reporter, s, ReportReasons.Spam, "Selling watches")).ShouldBe(HttpStatusCode.NoContent);
        (await ReportAsync(s.Reporter, s, ReportReasons.Harassment)).ShouldBe(HttpStatusCode.Conflict);
        (await ReportAsync(s.Author, s, ReportReasons.Spam)).ShouldBe(HttpStatusCode.Conflict);
        (await ReportAsync(s.Bystander, s, ReportReasons.Other)).ShouldBe(HttpStatusCode.BadRequest);
        (await ReportAsync(s.Bystander, s, "Boring")).ShouldBe(HttpStatusCode.BadRequest);
        (await ReportAsync(outsider, s, ReportReasons.Spam)).ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Moderators_see_one_queue_item_with_reasons_and_notes_but_not_who_reported()
    {
        using var s = await SetupAsync();
        (await ReportAsync(s.Reporter, s, ReportReasons.Spam, "Selling watches")).ShouldBe(HttpStatusCode.NoContent);
        (await ReportAsync(s.Bystander, s, ReportReasons.Spam)).ShouldBe(HttpStatusCode.NoContent);

        using (var member = await s.Bystander.GetAsync(Url($"/api/communities/{s.CommunityId}/reports")))
        {
            member.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var item = (await QueueAsync(s.Moderator, s)).ShouldHaveSingleItem();
        item.TargetType.ShouldBe(ReportTargets.Post);
        item.PostTitle.ShouldBe("Buy cheap watches");
        item.ReportCount.ShouldBe(2);
        item.Reasons.ShouldHaveSingleItem().ShouldBe(new ReportReasonCount(ReportReasons.Spam, 2));
        item.Notes.ShouldBe(["Selling watches"]);
        var json = await s.Moderator.GetStringAsync(Url($"/api/communities/{s.CommunityId}/reports"));
        json.ShouldNotContain(s.ReporterId.ToString());
        (await s.Moderator.GetFromJsonAsync<ReportCountResponse>(Url($"/api/communities/{s.CommunityId}/reports/count"))).ShouldNotBeNull().Open.ShouldBe(1);
    }

    [Fact]
    public async Task Hiding_a_post_leaves_it_to_its_author_and_the_moderators_and_tells_the_reporters_action_was_taken()
    {
        using var s = await SetupAsync();
        (await ReportAsync(s.Reporter, s, ReportReasons.Spam)).ShouldBe(HttpStatusCode.NoContent);

        (await ResolveAsync(s.Bystander, s, ModerationActions.Hide)).ShouldBe(HttpStatusCode.Forbidden);
        (await ResolveAsync(s.Moderator, s, ModerationActions.Hide)).ShouldBe(HttpStatusCode.NoContent);

        (await s.Bystander.GetAsync(PostUrl(s))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var feed = (await s.Bystander.GetFromJsonAsync<PagedResponse<PostResponse>>(Url($"/api/communities/{s.CommunityId}/posts"))).ShouldNotBeNull();
        feed.Items.ShouldNotContain(p => p.Id == s.Post.Id);
        var asAuthor = (await s.Author.GetFromJsonAsync<PostResponse>(PostUrl(s))).ShouldNotBeNull();
        asAuthor.IsHidden.ShouldBeTrue();
        asAuthor.CanUnhide.ShouldBeTrue(); // The author is the owner here, who also moderates.
        var asModerator = (await s.Moderator.GetFromJsonAsync<PostResponse>(PostUrl(s))).ShouldNotBeNull();
        asModerator.CanUnhide.ShouldBeTrue();

        (await factory.CountNotificationsAsync(s.ReporterId, ModerationNotificationTypes.ActionTaken)).ShouldBe(1);
        (await factory.CountNotificationsAsync(s.ReporterId, ModerationNotificationTypes.Kept)).ShouldBe(0);
        (await QueueAsync(s.Moderator, s)).ShouldBeEmpty();

        // Shown again by a moderator.
        (await s.Moderator.DeleteAsync(PostUrl(s, "/hidden"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await s.Bystander.GetAsync(PostUrl(s))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Keeping_tells_the_reporters_no_rule_was_broken()
    {
        using var s = await SetupAsync();
        (await ReportAsync(s.Reporter, s, ReportReasons.Misinformation)).ShouldBe(HttpStatusCode.NoContent);

        (await ResolveAsync(s.Moderator, s, ModerationActions.Keep)).ShouldBe(HttpStatusCode.NoContent);

        (await factory.CountNotificationsAsync(s.ReporterId, ModerationNotificationTypes.Kept)).ShouldBe(1);
        (await s.Bystander.GetAsync(PostUrl(s))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ResolveAsync(s.Moderator, s, ModerationActions.Keep)).ShouldBe(HttpStatusCode.NotFound);

        // A new report of the same post opens a new item.
        (await ReportAsync(s.Reporter, s, ReportReasons.Spam)).ShouldBe(HttpStatusCode.NoContent);
        (await QueueAsync(s.Moderator, s)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_reported_comment_is_deleted_and_its_author_warned_with_the_moderators_message()
    {
        using var s = await SetupAsync();
        using var comment = await s.Bystander.PostAsJsonAsync(PostUrl(s, "/comments"), new CreateCommentRequest("<p>You are all idiots</p>", null));
        var commentId = (await comment.Content.ReadFromJsonAsync<CommentListResponse>()).ShouldNotBeNull().Comments.ShouldHaveSingleItem().Id;
        (await ReportAsync(s.Reporter, s, ReportReasons.Harassment, commentId: commentId)).ShouldBe(HttpStatusCode.NoContent);
        (await QueueAsync(s.Moderator, s)).ShouldHaveSingleItem().CommentHtml.ShouldNotBeNull().ShouldContain("idiots");

        (await ResolveAsync(s.Moderator, s, ModerationActions.Delete, "Please stay polite.", commentId)).ShouldBe(HttpStatusCode.NoContent);

        var comments = (await s.Reporter.GetFromJsonAsync<CommentListResponse>(PostUrl(s, "/comments"))).ShouldNotBeNull();
        comments.Count.ShouldBe(0);
        (await NotificationContextAsync(s.BystanderId, ModerationNotificationTypes.Warning)).ShouldBe("Please stay polite.");
        (await factory.CountNotificationsAsync(s.ReporterId, ModerationNotificationTypes.ActionTaken)).ShouldBe(1);
    }

    [Fact]
    public async Task A_hidden_comment_is_seen_by_its_author_and_the_moderators_only()
    {
        using var s = await SetupAsync();
        using var comment = await s.Bystander.PostAsJsonAsync(PostUrl(s, "/comments"), new CreateCommentRequest("<p>Off topic</p>", null));
        var commentId = (await comment.Content.ReadFromJsonAsync<CommentListResponse>()).ShouldNotBeNull().Comments.ShouldHaveSingleItem().Id;

        (await s.Reporter.PutAsync(PostUrl(s, $"/comments/{commentId}/hidden"), null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await s.Moderator.PutAsync(PostUrl(s, $"/comments/{commentId}/hidden"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await s.Reporter.GetFromJsonAsync<CommentListResponse>(PostUrl(s, "/comments"))).ShouldNotBeNull().Comments.ShouldBeEmpty();
        var mine = (await s.Bystander.GetFromJsonAsync<CommentListResponse>(PostUrl(s, "/comments"))).ShouldNotBeNull().Comments.ShouldHaveSingleItem();
        mine.IsHidden.ShouldBeTrue();
        mine.CanUnhide.ShouldBeFalse();
        var moderated = (await s.Moderator.GetFromJsonAsync<CommentListResponse>(PostUrl(s, "/comments"))).ShouldNotBeNull().Comments.ShouldHaveSingleItem();
        moderated.CanUnhide.ShouldBeTrue();
        moderated.BodyHtml.ShouldContain("Off topic");
    }
}
