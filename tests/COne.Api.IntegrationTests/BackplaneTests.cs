using System.Net;
using System.Net.Http.Json;
using COne.Application.Notifications;
using COne.Contracts.Communities;
using COne.Contracts.Notifications;
using COne.Contracts.Posts;
using COne.Contracts.Users;
using COne.Infrastructure.Notifications;
using COne.Infrastructure.Persistence;
using COne.Infrastructure.Persistence.Repositories;
using COne.Infrastructure.Realtime;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace COne.Api.IntegrationTests;

/// <summary>Two Api replicas on one database and one Valkey backplane (CT-080 part 3).</summary>
public sealed class BackplaneFixture : IAsyncLifetime
{
    private const int Port = 6379;

    private readonly IContainer _cache = new ContainerBuilder("docker.io/valkey/valkey:8.1-alpine")
        .WithPortBinding(Port, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Ready to accept connections"))
        .Build();

    public BackplaneFixture() => Primary = new ApiFactory { Backplane = () => $"{_cache.Hostname}:{_cache.GetMappedPublicPort(Port)}" };

    public ApiFactory Primary { get; }

    public WebApplicationFactory<Program> Replica { get; private set; } = null!; // Set in InitializeAsync, before any test.

    public async Task InitializeAsync()
    {
        await _cache.StartAsync();
        await Primary.InitializeAsync();
        Replica = Primary.CreateReplica();
        _ = Replica.Server;

        // One of the two replicas leads: it holds the advisory lock and LISTENs for Worker signals.
        await using var connection = new NpgsqlConnection(Primary.DatabaseConnectionString);
        await connection.OpenAsync();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline)
        {
            await using var command = new NpgsqlCommand(
                "SELECT count(*) FROM pg_stat_activity WHERE query LIKE 'LISTEN %' AND state = 'idle'", connection);
            if ((long)(await command.ExecuteScalarAsync() ?? 0L) > 0)
            {
                return;
            }

            await Task.Delay(200);
        }

        throw new TimeoutException("No Api replica started listening for Worker signals.");
    }

    public async Task DisposeAsync()
    {
        await Replica.DisposeAsync();
        await Primary.DisposeAsync();
        await _cache.DisposeAsync();
    }
}

[Trait("Category", "Integration")]
public sealed class BackplaneTests(BackplaneFixture fixture) : IClassFixture<BackplaneFixture>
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
        var token = TestTokens.Create(subject, $"{subject}@tma.com.vn", "Replica User");
        var client = fixture.Primary.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var me = (await client.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull();
        return new Person(token, client, me);
    }

    /// <summary>A connection to the second replica; requests in the tests go to the first one.</summary>
    private async Task<HubConnection> ConnectToReplicaAsync(Person person)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(fixture.Replica.Server.BaseAddress, FeedHubContract.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => fixture.Replica.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(person.Token);
            })
            .Build();
        await connection.StartAsync();
        await connection.InvokeAsync(FeedHubContract.LeaveCommunity, Guid.NewGuid());
        return connection;
    }

    private static async Task<CommunityResponse> CreateCommunityAsync(Person owner, string name)
    {
        using var response = await owner.Client.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest(name, null, CommunityVisibilities.Public));
        return (await response.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
    }

    private static async Task<Guid> PublishAsync(Person author, CommunityResponse community, string title)
    {
        using var draftResponse = await author.Client.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/channels/{community.DefaultChannelId}/posts"), new CreatePostRequest(title, "<p>body</p>"));
        draftResponse.EnsureSuccessStatusCode();
        var draft = (await draftResponse.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        (await author.Client.PostAsync(Url($"/api/communities/{community.Id}/posts/{draft.Id}/publish"), null)).EnsureSuccessStatusCode();
        return draft.Id;
    }

    [Fact]
    public async Task A_notification_saved_on_one_replica_reaches_a_user_connected_to_the_other()
    {
        using var owner = await SignInAsync();
        using var invitee = await SignInAsync();
        var community = await CreateCommunityAsync(owner, "Across replicas");
        var arrived = new TaskCompletionSource<NotificationEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var connection = await ConnectToReplicaAsync(invitee);
        connection.On<NotificationEvent>(FeedHubContract.Notification, e => arrived.TrySetResult(e));

        using var invite = await owner.Client.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/invitations"), new InviteMembersRequest([invitee.Me.Email], MembershipRoles.Member, null));
        invite.StatusCode.ShouldBe(HttpStatusCode.OK);

        var pushed = await arrived.Task.WaitAsync(Wait);
        pushed.Type.ShouldBe("community.invitation");
        pushed.Title.ShouldBe("Across replicas");
    }

    [Fact]
    public async Task A_feed_event_on_one_replica_reaches_readers_on_the_other()
    {
        using var owner = await SignInAsync();
        using var member = await SignInAsync();
        var community = await CreateCommunityAsync(owner, "Feed across replicas");
        (await member.Client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var published = new TaskCompletionSource<FeedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var connection = await ConnectToReplicaAsync(member);
        connection.On<FeedEvent>(FeedHubContract.PostEvent, e =>
        {
            if (e.Kind == FeedEventKinds.Published)
            {
                published.TrySetResult(e);
            }
        });
        await connection.InvokeAsync(FeedHubContract.JoinCommunity, community.Id);

        var postId = await PublishAsync(owner, community, "Hello from replica one");

        (await published.Task.WaitAsync(Wait)).PostId.ShouldBe(postId);
    }

    [Fact]
    public async Task A_worker_notification_is_pushed_once_even_with_two_replicas()
    {
        using var owner = await SignInAsync();
        using var member = await SignInAsync();
        var community = await CreateCommunityAsync(owner, "Worker once");
        (await member.Client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var received = 0;
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var connection = await ConnectToReplicaAsync(member);
        connection.On<NotificationEvent>(FeedHubContract.Notification, _ =>
        {
            Interlocked.Increment(ref received);
            first.TrySetResult();
        });
        var postId = await PublishAsync(owner, community, "Announced by the worker");

        // What the Worker does: fan out and signal the Api through PostgreSQL.
        using (var scope = fixture.Primary.Services.CreateScope())
        {
            var interceptor = new NotificationPushInterceptor(
                new PostgresNotificationPush(scope.ServiceProvider.GetRequiredService<IServiceScopeFactory>()),
                scope.ServiceProvider.GetRequiredService<IEmailSender>(),
                scope.ServiceProvider.GetRequiredService<INotificationEmailScheduler>(),
                TimeProvider.System,
                NullLogger<NotificationPushInterceptor>.Instance);
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(fixture.Primary.DatabaseConnectionString).AddInterceptors(interceptor).Options;
            await using var context = new AppDbContext(options);
            (await new PostNotificationJob(new NotificationRepository(context), TimeProvider.System).RunAsync(postId, CancellationToken.None)).ShouldBe(1);
        }

        await first.Task.WaitAsync(Wait);
        await Task.Delay(TimeSpan.FromSeconds(3));
        Volatile.Read(ref received).ShouldBe(1);
    }
}
