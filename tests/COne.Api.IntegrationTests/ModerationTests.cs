using System.Net;
using System.Net.Http.Json;
using COne.Application.Moderation;
using COne.Application.Notifications;
using COne.Contracts.Communities;
using COne.Contracts.Moderation;
using COne.Contracts.Posts;
using COne.Contracts.Users;
using COne.Domain.Notifications;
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
        asAuthor.CanUnhide.ShouldBeFalse(); // The author is the owner here, but nobody moderates their own content.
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

    [Fact]
    public async Task A_warning_still_reaches_the_author_by_email_when_the_post_was_deleted()
    {
        using var s = await SetupAsync();
        (await ReportAsync(s.Reporter, s, ReportReasons.Spam)).ShouldBe(HttpStatusCode.NoContent);

        (await ResolveAsync(s.Moderator, s, ModerationActions.Delete, "Do not advertise here.")).ShouldBe(HttpStatusCode.NoContent);

        (await s.Bystander.GetAsync(PostUrl(s))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var warning = await db.Notifications.AsNoTracking().SingleAsync(n => n.UserId == s.AuthorId && n.Type == ModerationNotificationTypes.Warning);
        var outdated = await scope.ServiceProvider.GetRequiredService<INotificationEmailRepository>()
            .ListOutdatedAsync(s.AuthorId, [warning], DateTimeOffset.UtcNow, CancellationToken.None);
        outdated.ShouldBeEmpty();
        (await db.NotificationDeliveries.AsNoTracking().AnyAsync(d => d.NotificationId == warning.Id && d.Channel == NotificationChannel.Email))
            .ShouldBeTrue();
    }

    [Fact]
    public async Task The_same_report_sent_twice_at_once_gives_one_report_and_a_conflict()
    {
        using var s = await SetupAsync();

        var statuses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ReportAsync(s.Reporter, s, ReportReasons.Spam)));

        statuses.Count(c => c == HttpStatusCode.NoContent).ShouldBe(1);
        statuses.Count(c => c == HttpStatusCode.Conflict).ShouldBe(3);
        (await QueueAsync(s.Moderator, s)).ShouldHaveSingleItem().ReportCount.ShouldBe(1);
    }

    [Fact]
    public async Task Two_moderators_deciding_at_once_give_one_decision_and_one_notification()
    {
        using var s = await SetupAsync();
        using var created = await s.Bystander.PostAsJsonAsync(PostUrl(s, "/comments"), new CreateCommentRequest("<p>Spam</p>", null));
        var commentId = (await created.Content.ReadFromJsonAsync<CommentListResponse>()).ShouldNotBeNull().Comments.ShouldHaveSingleItem().Id;
        (await ReportAsync(s.Reporter, s, ReportReasons.Spam, commentId: commentId)).ShouldBe(HttpStatusCode.NoContent);

        var statuses = await Task.WhenAll(
            ResolveAsync(s.Moderator, s, ModerationActions.Keep, "First", commentId),
            ResolveAsync(s.Author, s, ModerationActions.Hide, "Second", commentId));

        statuses.Count(c => c == HttpStatusCode.NoContent).ShouldBe(1);
        statuses.Count(c => c == HttpStatusCode.NotFound).ShouldBe(1);
        ((await factory.CountNotificationsAsync(s.ReporterId, ModerationNotificationTypes.Kept))
         + (await factory.CountNotificationsAsync(s.ReporterId, ModerationNotificationTypes.ActionTaken))).ShouldBe(1);
        (await factory.CountNotificationsAsync(s.BystanderId, ModerationNotificationTypes.Warning)).ShouldBe(1);
    }

    [Fact]
    public async Task Moderators_do_not_handle_reports_about_their_own_content()
    {
        using var s = await SetupAsync();
        (await ReportAsync(s.Reporter, s, ReportReasons.Spam, "The owner advertises")).ShouldBe(HttpStatusCode.NoContent);

        // The post is the owner's: not in their queue, and they may not decide or hide it; the other moderator does.
        (await QueueAsync(s.Author, s)).ShouldBeEmpty();
        (await s.Author.GetFromJsonAsync<ReportCountResponse>(Url($"/api/communities/{s.CommunityId}/reports/count"))).ShouldNotBeNull().Open.ShouldBe(0);
        (await ResolveAsync(s.Author, s, ModerationActions.Keep)).ShouldBe(HttpStatusCode.Forbidden);
        (await s.Author.PutAsync(PostUrl(s, "/hidden"), null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await QueueAsync(s.Moderator, s)).ShouldHaveSingleItem();

        (await ResolveAsync(s.Moderator, s, ModerationActions.Hide)).ShouldBe(HttpStatusCode.NoContent);
        (await s.Author.DeleteAsync(PostUrl(s, "/hidden"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_reporter_who_reported_twice_over_time_is_told_once()
    {
        using var s = await SetupAsync();
        using var comment = await s.Bystander.PostAsJsonAsync(PostUrl(s, "/comments"), new CreateCommentRequest("<p>Spam</p>", null));
        var commentId = (await comment.Content.ReadFromJsonAsync<CommentListResponse>()).ShouldNotBeNull().Comments.ShouldHaveSingleItem().Id;
        (await ReportAsync(s.Reporter, s, ReportReasons.Spam)).ShouldBe(HttpStatusCode.NoContent);
        (await ReportAsync(s.Reporter, s, ReportReasons.Spam, commentId: commentId)).ShouldBe(HttpStatusCode.NoContent);
        (await ReportAsync(s.Moderator, s, ReportReasons.Spam)).ShouldBe(HttpStatusCode.NoContent);

        (await ResolveAsync(s.Moderator, s, ModerationActions.Hide)).ShouldBe(HttpStatusCode.NoContent);

        (await factory.CountNotificationsAsync(s.ReporterId, ModerationNotificationTypes.ActionTaken)).ShouldBe(1);
        (await factory.CountNotificationsAsync(await MeAsync(s.Moderator), ModerationNotificationTypes.ActionTaken)).ShouldBe(1);

        // The comment's report is a separate item and stays open.
        (await QueueAsync(s.Moderator, s)).ShouldHaveSingleItem().TargetType.ShouldBe(ReportTargets.Comment);
    }

    [Fact]
    public async Task A_plain_members_hidden_post_is_theirs_to_see_but_cannot_be_commented_reacted_saved_or_reminded_by_others()
    {
        using var s = await SetupAsync();
        using var channel = await s.Author.PostAsJsonAsync(Url($"/api/communities/{s.CommunityId}/channels"), new CreateChannelRequest("Open", true));
        var channelId = (await channel.Content.ReadFromJsonAsync<ChannelResponse>()).ShouldNotBeNull().Id;
        using var draft = await s.Bystander.PostAsJsonAsync(
            Url($"/api/communities/{s.CommunityId}/channels/{channelId}/posts"),
            new CreatePostRequest("Members sale", "<p>Cheap</p>", RequiresReadConfirmation: true, Importance: PostImportances.Important));
        var post = (await draft.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        (await s.Bystander.PostAsync(Url($"/api/communities/{s.CommunityId}/posts/{post.Id}/publish"), null)).EnsureSuccessStatusCode();
        var url = $"/api/communities/{s.CommunityId}/posts/{post.Id}";
        (await s.Reporter.PutAsync(Url($"{url}/bookmark"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var unreadBefore = (await s.Reporter.GetFromJsonAsync<UnreadCountResponse>(Url($"/api/communities/{s.CommunityId}/posts/important/unread")))
            .ShouldNotBeNull().Count;

        (await s.Moderator.PutAsync(Url($"{url}/hidden"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var own = (await s.Bystander.GetFromJsonAsync<PostResponse>(Url(url))).ShouldNotBeNull();
        own.IsHidden.ShouldBeTrue();
        own.CanUnhide.ShouldBeFalse();
        var feed = (await s.Bystander.GetFromJsonAsync<PagedResponse<PostResponse>>(Url($"/api/communities/{s.CommunityId}/posts"))).ShouldNotBeNull();
        feed.Items.ShouldContain(p => p.Id == post.Id);

        (await s.Reporter.GetAsync(Url(url))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await s.Reporter.GetAsync(Url($"{url}/comments"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await s.Reporter.PostAsJsonAsync(Url($"{url}/comments"), new CreateCommentRequest("<p>Hello</p>", null))).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await s.Reporter.PostAsJsonAsync(Url($"{url}/reactions"), new ToggleReactionRequest("👍"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await s.Reporter.PostAsync(Url($"{url}/confirm"), null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var saved = (await s.Reporter.GetFromJsonAsync<PagedResponse<SavedItemResponse>>(Url("/api/me/bookmarks"))).ShouldNotBeNull();
        saved.Items.ShouldNotContain(i => i.TargetId == post.Id);
        (await s.Reporter.GetFromJsonAsync<UnreadCountResponse>(Url($"/api/communities/{s.CommunityId}/posts/important/unread")))
            .ShouldNotBeNull().Count.ShouldBe(unreadBefore - 1);

        // The author may still write on it, but mentions do not go out of hidden content, and members are not reminded of it.
        var mention = $"<p>See <span class=\"mention\" data-user-id=\"{s.ReporterId}\">@Reporter</span></p>";
        (await s.Bystander.PostAsJsonAsync(Url($"{url}/comments"), new CreateCommentRequest(mention, null))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await factory.CountNotificationsAsync(s.ReporterId, "comment.mention")).ShouldBe(0);
        (await s.Bystander.PostAsync(Url($"{url}/remind"), null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await factory.CountNotificationsAsync(s.ReporterId, "post.read.reminder")).ShouldBe(0);
    }

    [Fact]
    public async Task A_hidden_comment_with_replies_is_a_placeholder_without_its_reactions()
    {
        using var s = await SetupAsync();
        using var created = await s.Bystander.PostAsJsonAsync(PostUrl(s, "/comments"), new CreateCommentRequest("<p>Off topic</p>", null));
        var commentId = (await created.Content.ReadFromJsonAsync<CommentListResponse>()).ShouldNotBeNull().Comments.ShouldHaveSingleItem().Id;
        (await s.Reporter.PostAsJsonAsync(PostUrl(s, "/comments"), new CreateCommentRequest("<p>Agreed</p>", commentId))).EnsureSuccessStatusCode();
        (await s.Reporter.PostAsJsonAsync(PostUrl(s, $"/comments/{commentId}/reactions"), new ToggleReactionRequest("👍"))).EnsureSuccessStatusCode();

        (await s.Moderator.PutAsync(PostUrl(s, $"/comments/{commentId}/hidden"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var thread = (await s.Reporter.GetFromJsonAsync<CommentListResponse>(PostUrl(s, "/comments"))).ShouldNotBeNull().Comments.ShouldHaveSingleItem();
        thread.IsDeleted.ShouldBeTrue();
        thread.BodyHtml.ShouldBeEmpty();
        thread.Reactions.ShouldBeEmpty();
        thread.IsHidden.ShouldBeFalse();
        thread.Replies.ShouldHaveSingleItem().BodyHtml.ShouldContain("Agreed");
        (await s.Reporter.PostAsJsonAsync(PostUrl(s, $"/comments/{commentId}/reactions"), new ToggleReactionRequest("👍"))).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        (await s.Reporter.PostAsJsonAsync(PostUrl(s, "/comments"), new CreateCommentRequest("<p>Again</p>", commentId))).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Keeping_with_a_warning_tells_reporters_action_was_taken_and_the_author_the_message_and_title()
    {
        using var s = await SetupAsync();
        (await ReportAsync(s.Reporter, s, ReportReasons.Spam)).ShouldBe(HttpStatusCode.NoContent);

        (await ResolveAsync(s.Moderator, s, ModerationActions.Keep, new string('x', 201))).ShouldBe(HttpStatusCode.BadRequest);
        (await ResolveAsync(s.Moderator, s, ModerationActions.Keep, "Keep it on topic.")).ShouldBe(HttpStatusCode.NoContent);

        (await factory.CountNotificationsAsync(s.ReporterId, ModerationNotificationTypes.ActionTaken)).ShouldBe(1);
        (await factory.CountNotificationsAsync(s.ReporterId, ModerationNotificationTypes.Kept)).ShouldBe(0);
        using var scope = factory.Services.CreateScope();
        var warning = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Notifications.AsNoTracking()
            .SingleAsync(n => n.UserId == s.AuthorId && n.Type == ModerationNotificationTypes.Warning);
        warning.Context.ShouldBe("Keep it on topic.");
        warning.Title.ShouldBe("Buy cheap watches");
        (await s.Bystander.GetAsync(PostUrl(s))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
