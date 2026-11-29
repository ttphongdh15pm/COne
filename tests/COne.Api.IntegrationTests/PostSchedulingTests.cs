using System.Net;
using System.Net.Http.Json;
using COne.Application.Posts;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using COne.Infrastructure.Persistence;
using COne.Infrastructure.Realtime;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace COne.Api.IntegrationTests;

/// <summary>Scheduled publishing, pinning and end dates (CT-031, FR-21).</summary>
[Trait("Category", "Integration")]
public sealed class PostSchedulingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private sealed record Setup(HttpClient Owner, HttpClient Member, string MemberToken, CommunityResponse Community) : IDisposable
    {
        public Uri Posts(string suffix = "") => Url($"/api/communities/{Community.Id}/posts{suffix}");

        public void Dispose()
        {
            Owner.Dispose();
            Member.Dispose();
        }
    }

    private async Task<Setup> SetupAsync()
    {
        var owner = factory.CreateNewUserClient();
        var memberToken = TestTokens.Create($"sub-{Guid.NewGuid():N}", $"m-{Guid.NewGuid():N}@tma.com.vn", "Member");
        var member = factory.CreateClient();
        member.DefaultRequestHeaders.Authorization = new("Bearer", memberToken);
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Planned", null, CommunityVisibilities.Public));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        (await member.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return new Setup(owner, member, memberToken, community);
    }

    private static async Task<PostResponse> DraftAsync(Setup s, string title = "Planned news")
    {
        using var response = await s.Owner.PostAsJsonAsync(
            Url($"/api/communities/{s.Community.Id}/channels/{s.Community.DefaultChannelId}/posts"), new CreatePostRequest(title, "<p>later</p>"));
        return (await response.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
    }

    private static async Task<PostResponse> PublishedAsync(Setup s, string title)
    {
        var draft = await DraftAsync(s, title);
        using var response = await s.Owner.PostAsync(s.Posts($"/{draft.Id}/publish"), null);
        return (await response.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
    }

    private static async Task<List<PostResponse>> FeedAsync(Setup s, string path = "") =>
        [.. (await s.Member.GetFromJsonAsync<PagedResponse<PostResponse>>(s.Posts(path))).ShouldNotBeNull().Items];

    /// <summary>Moves a scheduled post's time into the past, as if the time had come.</summary>
    private async Task MakeDueAsync(Guid postId)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE posts SET publish_at = now() - interval '1 minute' WHERE id = {postId}");
    }

    private async Task<int> RunSchedulerAsync()
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PublishDuePostsJob>().RunAsync(CancellationToken.None);
    }

    [Fact]
    public async Task A_scheduled_post_waits_then_goes_out_by_itself()
    {
        using var s = await SetupAsync();
        var draft = await DraftAsync(s);
        var at = TimeProvider.System.GetUtcNow().AddHours(2);

        using var schedule = await s.Owner.PostAsJsonAsync(s.Posts($"/{draft.Id}/schedule"), new SchedulePostRequest(at));

        schedule.StatusCode.ShouldBe(HttpStatusCode.OK);
        var scheduled = (await schedule.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        scheduled.Status.ShouldBe(PostStatuses.Scheduled);
        scheduled.ScheduledFor.ShouldNotBeNull().ShouldBe(at, TimeSpan.FromMilliseconds(1));
        scheduled.PublishedAt.ShouldBeNull();
        (await FeedAsync(s)).ShouldBeEmpty();
        (await RunSchedulerAsync()).ShouldBe(0);

        await MakeDueAsync(draft.Id);
        (await RunSchedulerAsync()).ShouldBeGreaterThanOrEqualTo(1);

        var feed = await FeedAsync(s);
        feed.ShouldHaveSingleItem().Status.ShouldBe(PostStatuses.Published);
        feed[0].EditedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Scheduled_posts_are_edited_moved_or_cancelled_before_their_time()
    {
        using var s = await SetupAsync();
        var draft = await DraftAsync(s);
        var now = TimeProvider.System.GetUtcNow();
        (await s.Owner.PostAsJsonAsync(s.Posts($"/{draft.Id}/schedule"), new SchedulePostRequest(now.AddHours(2)))).EnsureSuccessStatusCode();

        using var edit = await s.Owner.PutAsJsonAsync(s.Posts($"/{draft.Id}"), new UpdatePostRequest("Planned news (fixed)", "<p>later</p>"));
        using var move = await s.Owner.PostAsJsonAsync(s.Posts($"/{draft.Id}/schedule"), new SchedulePostRequest(now.AddDays(1)));
        using var past = await s.Owner.PostAsJsonAsync(s.Posts($"/{draft.Id}/schedule"), new SchedulePostRequest(now.AddMinutes(-5)));
        using var cancel = await s.Owner.PostAsync(s.Posts($"/{draft.Id}/unschedule"), null);

        edit.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await edit.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull().EditedAt.ShouldBeNull();
        (await move.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull().ScheduledFor.ShouldNotBeNull().ShouldBe(now.AddDays(1), TimeSpan.FromMilliseconds(1));
        past.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await cancel.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull().Status.ShouldBe(PostStatuses.Draft);
        (await s.Owner.GetFromJsonAsync<List<PostResponse>>(s.Posts("/drafts"))).ShouldNotBeNull().Select(p => p.Id).ShouldContain(draft.Id);
    }

    [Fact]
    public async Task Members_in_open_channels_post_but_do_not_schedule()
    {
        using var s = await SetupAsync();
        using var channel = await s.Owner.PostAsJsonAsync(Url($"/api/communities/{s.Community.Id}/channels"), new CreateChannelRequest("Open", true));
        var open = (await channel.Content.ReadFromJsonAsync<ChannelResponse>()).ShouldNotBeNull();
        using var created = await s.Member.PostAsJsonAsync(Url($"/api/communities/{s.Community.Id}/channels/{open.Id}/posts"), new CreatePostRequest("Mine", null));
        var draft = (await created.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();

        using var schedule = await s.Member.PostAsJsonAsync(s.Posts($"/{draft.Id}/schedule"), new SchedulePostRequest(TimeProvider.System.GetUtcNow().AddHours(1)));

        schedule.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Pinned_posts_come_first_and_a_channel_holds_three()
    {
        using var s = await SetupAsync();
        var posts = new List<PostResponse>();
        for (var i = 1; i <= 4; i++)
        {
            posts.Add(await PublishedAsync(s, $"News {i}"));
        }

        foreach (var post in posts.Take(3))
        {
            (await s.Owner.PostAsync(s.Posts($"/{post.Id}/pin"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var fourth = await s.Owner.PostAsync(s.Posts($"/{posts[3].Id}/pin"), null);
        using var byMember = await s.Member.PostAsync(s.Posts($"/{posts[0].Id}/unpin"), null);

        fourth.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        byMember.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var feed = await FeedAsync(s);
        feed.Take(3).ShouldAllBe(p => p.IsPinned);
        feed[3].Id.ShouldBe(posts[3].Id);

        (await s.Owner.PostAsync(s.Posts($"/{posts[0].Id}/unpin"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await s.Owner.PostAsync(s.Posts($"/{posts[3].Id}/pin"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await FeedAsync(s))[0].IsPinned.ShouldBeTrue();
    }

    [Fact]
    public async Task Expired_posts_leave_the_feed_and_stay_in_the_archive()
    {
        using var s = await SetupAsync();
        var lasting = await PublishedAsync(s, "Lasting");
        var expiring = await PublishedAsync(s, "Expiring");
        using var expiry = await s.Owner.PutAsJsonAsync(s.Posts($"/{expiring.Id}/expiry"), new SetPostExpiryRequest(TimeProvider.System.GetUtcNow().AddDays(1)));
        using var pastExpiry = await s.Owner.PutAsJsonAsync(s.Posts($"/{lasting.Id}/expiry"), new SetPostExpiryRequest(TimeProvider.System.GetUtcNow().AddDays(-1)));
        expiry.StatusCode.ShouldBe(HttpStatusCode.OK);
        pastExpiry.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FeedAsync(s)).Count.ShouldBe(2);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE posts SET expires_at = now() - interval '1 minute' WHERE id = {expiring.Id}");
        }

        (await FeedAsync(s)).ShouldHaveSingleItem().Id.ShouldBe(lasting.Id);
        (await FeedAsync(s, "/archive")).ShouldHaveSingleItem().Id.ShouldBe(expiring.Id);
        (await s.Member.GetAsync(s.Posts($"/{expiring.Id}"))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Posts_published_by_the_worker_reach_clients_through_the_database()
    {
        using var s = await SetupAsync();
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, FeedHubContract.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(s.MemberToken);
            })
            .Build();
        var received = new TaskCompletionSource<FeedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<FeedEvent>(FeedHubContract.PostEvent, e => received.TrySetResult(e));
        await connection.StartAsync();
        await connection.InvokeAsync(FeedHubContract.JoinCommunity, s.Community.Id);
        var draft = await DraftAsync(s);
        (await s.Owner.PostAsJsonAsync(s.Posts($"/{draft.Id}/schedule"), new SchedulePostRequest(TimeProvider.System.GetUtcNow().AddHours(1)))).EnsureSuccessStatusCode();
        await MakeDueAsync(draft.Id);

        // What the Worker does: the same job, with the PostgreSQL notifier instead of the hub.
        using (var scope = factory.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var posts = ActivatorUtilities.CreateInstance<PostService>(services, new PostgresFeedNotifier(services.GetRequiredService<AppDbContext>(), Microsoft.Extensions.Logging.Abstractions.NullLogger<PostgresFeedNotifier>.Instance));
            (await new PublishDuePostsJob(posts).RunAsync(CancellationToken.None)).ShouldBeGreaterThanOrEqualTo(1);
        }

        var feedEvent = await received.Task.WaitAsync(TimeSpan.FromSeconds(15));
        feedEvent.Kind.ShouldBe(FeedEventKinds.Published);
        feedEvent.PostId.ShouldBe(draft.Id);
    }
}
