using System.Text.Json;
using System.Threading.Channels;
using COne.Application.Notifications;
using COne.Application.Posts;
using COne.Domain.Posts;
using COne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace COne.Infrastructure.Realtime;

/// <summary>A feed change that happened outside the Api (scheduled publishing in the Worker, CT-031).</summary>
public sealed record PostFeedSignal(string Kind, Guid CommunityId, Guid ChannelId, Guid PostId);

/// <summary>Receives <see cref="PostFeedSignal"/>s in the Api, which forwards them to connected clients.</summary>
public interface IPostFeedSignalHandler
{
    Task HandleAsync(PostFeedSignal signal, CancellationToken cancellationToken);
}

/// <summary>
/// The Worker has no SignalR clients, so it tells the Api through PostgreSQL (NOTIFY on channel <see cref="Channel"/>);
/// no extra service is needed. Notifications are best effort: a missed one only means a reader reloads by hand.
/// </summary>
/// <summary>Best effort, like the Api's hub notifier: the post is already saved, so a failure is only logged.</summary>
public sealed partial class PostgresFeedNotifier(AppDbContext context, ILogger<PostgresFeedNotifier> logger) : IPostNotifier
{
    public const string Channel = "cone_feed";

    public Task PublishedAsync(Post post, CancellationToken cancellationToken) => NotifyAsync("Published", post, cancellationToken);

    public Task UpdatedAsync(Post post, CancellationToken cancellationToken) =>
        post.IsPublished ? NotifyAsync("Updated", post, cancellationToken) : Task.CompletedTask;

    public Task DeletedAsync(Post post, CancellationToken cancellationToken) =>
        post.IsPublished ? NotifyAsync("Deleted", post, cancellationToken) : Task.CompletedTask;

    private async Task NotifyAsync(string kind, Post post, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(post);
        var payload = JsonSerializer.Serialize(new PostFeedSignal(kind, post.CommunityId, post.ChannelId, post.Id));
        try
        {
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_notify({Channel}, {payload})", cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotifyFailed(logger, kind, post.Id, exception.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not signal the {Kind} event of post {PostId}: {Reason}")]
    private static partial void LogNotifyFailed(ILogger logger, string kind, Guid postId, string reason);
}

/// <summary>
/// Notifications saved in the Worker (the post fan-out, CT-080) reach their online readers through the Api: the ids go
/// over PostgreSQL NOTIFY on channel <see cref="Channel"/>, in chunks that stay well below the 8000-byte payload limit.
/// </summary>
public sealed class PostgresNotificationPush(IServiceScopeFactory scopes) : INotificationPush
{
    public const string Channel = "cone_notifications";

    private const int ChunkSize = 100;

    public async Task PushAsync(IReadOnlyList<Guid> notificationIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notificationIds);

        // A context of its own: this runs while the context that saved the notifications finishes its save.
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var chunk in notificationIds.Chunk(ChunkSize))
        {
            var payload = JsonSerializer.Serialize(chunk);
            await context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_notify({Channel}, {payload})", cancellationToken);
        }
    }
}

/// <summary>
/// LISTENs for Worker signals in the Api: feed changes go to the <see cref="IPostFeedSignalHandler"/>, new notification ids
/// to the Api's <see cref="INotificationPush"/>.
/// </summary>
public sealed partial class PostgresFeedListener(
    IConfiguration configuration,
    IPostFeedSignalHandler handler,
    INotificationPush notifications,
    ILogger<PostgresFeedListener> logger,
    TimeProvider timeProvider)
    : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    /// <summary>The advisory lock that makes one Api replica the forwarder of Worker signals ("COne" + 1).</summary>
    public const long LeaderLockKey = 0x434F_6E65_0001;

    private sealed record Signal(PostFeedSignal? Feed, Guid[]? NotificationIds);

    private static async Task<bool> TryLeadAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(@key)", connection);
        command.Parameters.AddWithValue("key", LeaderLockKey);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var signals = System.Threading.Channels.Channel.CreateUnbounded<Signal>(new UnboundedChannelOptions { SingleReader = true });
        var forwarding = ForwardAsync(signals.Reader, stoppingToken);
        // Keepalive: a half-open connection would otherwise keep the leader lock (and silence every replica) for hours.
        var connectionString = new NpgsqlConnectionStringBuilder(InfrastructureServiceCollectionExtensions.BuildConnectionString(configuration))
        {
            KeepAlive = 30,
            TcpKeepAlive = true,
        }.ConnectionString;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync(stoppingToken);

                // With the Redis backplane every replica reaches every client, so only one replica may forward Worker
                // signals, or clients would get each event once per replica (CT-080). The leader holds a session
                // advisory lock on this connection; when it stops or loses the connection, another replica takes over.
                if (RealtimeBackplane.IsEnabled(configuration) && !await TryLeadAsync(connection, stoppingToken))
                {
                    await connection.CloseAsync();
                    await Task.Delay(RetryDelay, timeProvider, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    continue;
                }

                connection.Notification += (_, args) =>
                {
                    if (TryRead(args.Channel, args.Payload) is { } signal)
                    {
                        signals.Writer.TryWrite(signal);
                    }
                };
                await using (var listen = new NpgsqlCommand(
                    $"LISTEN {PostgresFeedNotifier.Channel}; LISTEN {PostgresNotificationPush.Channel}", connection))
                {
                    await listen.ExecuteNonQueryAsync(stoppingToken);
                }

                LogListening(logger);
                while (!stoppingToken.IsCancellationRequested)
                {
                    await connection.WaitAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                LogRetrying(logger, exception.Message);
                await Task.Delay(RetryDelay, timeProvider, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        signals.Writer.TryComplete();
        await forwarding.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async Task ForwardAsync(ChannelReader<Signal> reader, CancellationToken cancellationToken)
    {
        await foreach (var signal in reader.ReadAllAsync(cancellationToken))
        {
            try
            {
                if (signal.Feed is { } feed)
                {
                    await handler.HandleAsync(feed, cancellationToken);
                }
                else if (signal.NotificationIds is { Length: > 0 } ids)
                {
                    await notifications.PushAsync(ids, cancellationToken);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogRetrying(logger, exception.Message);
            }
        }
    }

    private static Signal? TryRead(string channel, string payload)
    {
        try
        {
            return channel == PostgresNotificationPush.Channel
                ? new Signal(null, JsonSerializer.Deserialize<Guid[]>(payload))
                : new Signal(JsonSerializer.Deserialize<PostFeedSignal>(payload), null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Listening for feed notifications from the worker")]
    private static partial void LogListening(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Feed notifications from the worker are interrupted: {Reason}")]
    private static partial void LogRetrying(ILogger logger, string reason);
}
