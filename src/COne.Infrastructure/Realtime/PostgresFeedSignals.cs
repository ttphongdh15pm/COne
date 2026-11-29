using System.Text.Json;
using System.Threading.Channels;
using COne.Application.Posts;
using COne.Domain.Posts;
using COne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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
public sealed class PostgresFeedNotifier(AppDbContext context) : IPostNotifier
{
    public const string Channel = "cone_feed";

    public Task PublishedAsync(Post post, CancellationToken cancellationToken) => NotifyAsync("Published", post, cancellationToken);

    public Task UpdatedAsync(Post post, CancellationToken cancellationToken) =>
        post.IsPublished ? NotifyAsync("Updated", post, cancellationToken) : Task.CompletedTask;

    public Task DeletedAsync(Post post, CancellationToken cancellationToken) =>
        post.IsPublished ? NotifyAsync("Deleted", post, cancellationToken) : Task.CompletedTask;

    private Task NotifyAsync(string kind, Post post, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(post);
        var payload = JsonSerializer.Serialize(new PostFeedSignal(kind, post.CommunityId, post.ChannelId, post.Id));
        return context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_notify({Channel}, {payload})", cancellationToken);
    }
}

/// <summary>LISTENs for Worker notifications in the Api and hands them to the <see cref="IPostFeedSignalHandler"/>.</summary>
public sealed partial class PostgresFeedListener(
    IConfiguration configuration, IPostFeedSignalHandler handler, ILogger<PostgresFeedListener> logger, TimeProvider timeProvider)
    : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var signals = System.Threading.Channels.Channel.CreateUnbounded<PostFeedSignal>(new UnboundedChannelOptions { SingleReader = true });
        var forwarding = ForwardAsync(signals.Reader, stoppingToken);
        var connectionString = InfrastructureServiceCollectionExtensions.BuildConnectionString(configuration);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync(stoppingToken);
                connection.Notification += (_, args) =>
                {
                    if (TryRead(args.Payload) is { } signal)
                    {
                        signals.Writer.TryWrite(signal);
                    }
                };
                await using (var listen = new NpgsqlCommand($"LISTEN {PostgresFeedNotifier.Channel}", connection))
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

    private async Task ForwardAsync(ChannelReader<PostFeedSignal> reader, CancellationToken cancellationToken)
    {
        await foreach (var signal in reader.ReadAllAsync(cancellationToken))
        {
            try
            {
                await handler.HandleAsync(signal, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogRetrying(logger, exception.Message);
            }
        }
    }

    private static PostFeedSignal? TryRead(string payload)
    {
        try
        {
            return JsonSerializer.Deserialize<PostFeedSignal>(payload);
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
