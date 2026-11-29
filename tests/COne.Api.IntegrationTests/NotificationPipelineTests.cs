using System.Net;
using System.Net.Http.Json;
using COne.Application.Notifications;
using COne.Contracts.Communities;
using COne.Contracts.Notifications;
using COne.Contracts.Posts;
using COne.Contracts.Users;
using COne.Domain.Notifications;
using COne.Infrastructure.Notifications;
using COne.Infrastructure.Persistence;
using COne.Infrastructure.Persistence.Repositories;
using COne.Infrastructure.Realtime;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace COne.Api.IntegrationTests;

/// <summary>The notification pipeline (CT-080): one path for every notification, pushed to its user, delivery status kept.</summary>
[Trait("Category", "Integration")]
public sealed class NotificationPipelineTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    private static Uri Url(string path) => new(path, UriKind.Relative);

    private sealed record Person(string Token, HttpClient Client, MeResponse Me) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }

    private async Task<Person> SignInAsync()
    {
        var subject = $"sub-{Guid.NewGuid():N}";
        var token = TestTokens.Create(subject, $"{subject}@tma.com.vn", "Notified User");
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var me = (await client.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull();
        return new Person(token, client, me);
    }

    private async Task<HubConnection> ConnectAsync(Person person, List<NotificationEvent> received, SemaphoreSlim arrived)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, FeedHubContract.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(person.Token);
            })
            .Build();
        connection.On<NotificationEvent>(FeedHubContract.Notification, e =>
        {
            lock (received)
            {
                received.Add(e);
            }

            arrived.Release();
        });
        await connection.StartAsync();

        // Invocations run after OnConnectedAsync, so once this returns the connection is in its user's group.
        await connection.InvokeAsync(FeedHubContract.LeaveCommunity, Guid.NewGuid());
        return connection;
    }

    private static async Task<CommunityResponse> CreateCommunityAsync(Person owner, string name)
    {
        using var response = await owner.Client.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest(name, null, CommunityVisibilities.Public));
        return (await response.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
    }

    private static async Task<PostResponse> PublishAsync(Person author, CommunityResponse community, string title, string importance)
    {
        using var draftResponse = await author.Client.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/channels/{community.DefaultChannelId}/posts"),
            new CreatePostRequest(title, "<p>body</p>", Importance: importance));
        draftResponse.EnsureSuccessStatusCode();
        var draft = (await draftResponse.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        (await author.Client.PostAsync(Url($"/api/communities/{community.Id}/posts/{draft.Id}/publish"), null)).EnsureSuccessStatusCode();
        return draft;
    }

    private async Task<List<Notification>> NotificationsAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Notifications.AsNoTracking()
            .Include(n => n.Deliveries)
            .Where(n => n.UserId == userId)
            .ToListAsync();
    }

    /// <summary>What the Worker does: the fan-out job, with the PostgreSQL bridge instead of the hub.</summary>
    private async Task<int> RunFanOutLikeTheWorkerAsync(Guid postId)
    {
        using var scope = factory.Services.CreateScope();
        var interceptor = new NotificationPushInterceptor(
            new PostgresNotificationPush(scope.ServiceProvider.GetRequiredService<IServiceScopeFactory>()),
            NullLogger<NotificationPushInterceptor>.Instance);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(factory.DatabaseConnectionString)
            .AddInterceptors(interceptor)
            .Options;
        await using var context = new AppDbContext(options);
        var job = new PostNotificationJob(new NotificationRepository(context), TimeProvider.System);
        return await job.RunAsync(postId, CancellationToken.None);
    }

    [Fact]
    public async Task A_notification_saved_in_the_api_reaches_its_user_and_is_marked_sent()
    {
        using var owner = await SignInAsync();
        using var invitee = await SignInAsync();
        using var bystander = await SignInAsync();
        var community = await CreateCommunityAsync(owner, "Invites live");
        var received = new List<NotificationEvent>();
        var arrived = new SemaphoreSlim(0);
        var othersReceived = new List<NotificationEvent>();
        await using var connection = await ConnectAsync(invitee, received, arrived);
        await using var otherConnection = await ConnectAsync(bystander, othersReceived, new SemaphoreSlim(0));

        using var invite = await owner.Client.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/invitations"), new InviteMembersRequest([invitee.Me.Email], MembershipRoles.Member, null));
        invite.StatusCode.ShouldBe(HttpStatusCode.OK);

        (await arrived.WaitAsync(Wait)).ShouldBeTrue("the invitation notification did not arrive");
        NotificationEvent pushed;
        lock (received)
        {
            pushed = received.ShouldHaveSingleItem();
        }

        pushed.Type.ShouldBe("community.invitation");
        pushed.Title.ShouldBe("Invites live");
        pushed.Priority.ShouldBe(NotificationPriorities.Normal);
        var stored = (await NotificationsAsync(invitee.Me.Id)).ShouldHaveSingleItem();
        stored.Id.ShouldBe(pushed.Id);
        stored.Deliveries.ShouldHaveSingleItem().Status.ShouldBe(DeliveryStatus.Sent);

        // Notifications go to their own user only.
        lock (othersReceived)
        {
            othersReceived.ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Publishing_a_post_fans_out_to_members_except_the_author_and_pushes_through_the_worker_bridge()
    {
        using var owner = await SignInAsync();
        using var member = await SignInAsync();
        using var outsider = await SignInAsync();
        var community = await CreateCommunityAsync(owner, "Fan-out");
        (await member.Client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var received = new List<NotificationEvent>();
        var arrived = new SemaphoreSlim(0);
        await using var connection = await ConnectAsync(member, received, arrived);

        var post = await PublishAsync(owner, community, "Server maintenance", PostImportances.Urgent);

        factory.Announcements.Published.ShouldContain(post.Id);
        (await RunFanOutLikeTheWorkerAsync(post.Id)).ShouldBe(1);
        (await arrived.WaitAsync(Wait)).ShouldBeTrue("the post notification did not arrive through the listener");
        NotificationEvent pushed;
        lock (received)
        {
            pushed = received.ShouldHaveSingleItem();
        }

        pushed.Type.ShouldBe(PostNotificationTypes.Urgent);
        pushed.Priority.ShouldBe(NotificationPriorities.High);
        pushed.Title.ShouldBe("Server maintenance");
        pushed.Context.ShouldBe("Fan-out");
        pushed.TargetId.ShouldBe(post.Id);
        (await NotificationsAsync(owner.Me.Id)).ShouldNotContain(n => n.TargetId == post.Id);
        (await NotificationsAsync(outsider.Me.Id)).ShouldBeEmpty();

        // The listener marks the in-app delivery sent once the hub has it.
        var deadline = DateTimeOffset.UtcNow + Wait;
        DeliveryStatus status;
        do
        {
            status = (await NotificationsAsync(member.Me.Id)).Single(n => n.TargetId == post.Id).Deliveries.Single().Status;
            if (status == DeliveryStatus.Sent)
            {
                break;
            }

            await Task.Delay(200);
        }
        while (DateTimeOffset.UtcNow < deadline);

        status.ShouldBe(DeliveryStatus.Sent);

        // A retry of the job writes nothing new.
        (await RunFanOutLikeTheWorkerAsync(post.Id)).ShouldBe(0);
    }

    [Fact]
    public async Task A_deleted_post_is_not_announced()
    {
        using var owner = await SignInAsync();
        using var member = await SignInAsync();
        var community = await CreateCommunityAsync(owner, "Deleted news");
        (await member.Client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var post = await PublishAsync(owner, community, "Oops", PostImportances.Normal);
        (await owner.Client.DeleteAsync(Url($"/api/communities/{community.Id}/posts/{post.Id}"))).EnsureSuccessStatusCode();

        (await RunFanOutLikeTheWorkerAsync(post.Id)).ShouldBe(0);
        (await NotificationsAsync(member.Me.Id)).ShouldBeEmpty();
    }
}
