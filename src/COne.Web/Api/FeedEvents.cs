using COne.Contracts.Posts;
using COne.Web.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace COne.Web.Api;

/// <summary>Realtime feed events for components (CT-030).</summary>
public interface IFeedEvents
{
    /// <summary>Calls <paramref name="handler"/> for every event of the community until the subscription is disposed.</summary>
    Task<IAsyncDisposable> SubscribeAsync(Guid communityId, Func<FeedEvent, Task> handler, CancellationToken cancellationToken);
}

/// <summary>
/// One SignalR connection to the Api's feed hub per browser session (Blazor circuit). The browser never talks to the
/// Api; this server-side connection receives events and the component re-renders over the circuit it already has.
/// </summary>
public sealed partial class FeedEvents(
    IConfiguration configuration, AuthenticationStateProvider authenticationState, IAccessTokenProvider tokens, ILogger<FeedEvents> logger)
    : IFeedEvents, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<Guid, List<Func<FeedEvent, Task>>> _handlers = [];
    private HubConnection? _connection;

    public async Task<IAsyncDisposable> SubscribeAsync(Guid communityId, Func<FeedEvent, Task> handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (!_handlers.TryGetValue(communityId, out var list))
            {
                list = [];
                _handlers[communityId] = list;
                await connection.InvokeAsync(FeedHubContract.JoinCommunity, communityId, cancellationToken).ConfigureAwait(false);
            }

            list.Add(handler);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Realtime is a convenience: without it the feed still works, it just does not update by itself.
            LogUnavailable(logger, exception.Message);
        }
        finally
        {
            _gate.Release();
        }

        return new Subscription(this, communityId, handler);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync().ConfigureAwait(false);
        }

        _gate.Dispose();
    }

    private async Task<HubConnection> ConnectAsync(CancellationToken cancellationToken)
    {
        if (_connection is not null)
        {
            return _connection;
        }

        var baseUrl = (configuration["Api:BaseUrl"] ?? "http://localhost:5080").TrimEnd('/');
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(baseUrl + FeedHubContract.Path), options =>
            {
                // One WebSocket and no negotiate request: with several api replicas behind one name (CT-080), both
                // requests of a negotiated connection could land on different replicas.
                options.SkipNegotiation = true;
                options.Transports = HttpTransportType.WebSockets;
                options.AccessTokenProvider = async () =>
                {
                    var state = await authenticationState.GetAuthenticationStateAsync().ConfigureAwait(false);
                    return await tokens.GetAccessTokenAsync(state.User, CancellationToken.None).ConfigureAwait(false);
                };
            })
            .WithAutomaticReconnect()
            .Build();

        connection.On<FeedEvent>(FeedHubContract.PostEvent, DispatchAsync);

        // Groups are per connection: join them again after a reconnect.
        connection.Reconnected += async _ =>
        {
            foreach (var communityId in _handlers.Keys.ToList())
            {
                await connection.InvokeAsync(FeedHubContract.JoinCommunity, communityId).ConfigureAwait(false);
            }
        };

        await connection.StartAsync(cancellationToken).ConfigureAwait(false);
        _connection = connection;
        return connection;
    }

    private async Task DispatchAsync(FeedEvent feedEvent)
    {
        List<Func<FeedEvent, Task>> handlers;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            handlers = _handlers.TryGetValue(feedEvent.CommunityId, out var list) ? [.. list] : [];
        }
        finally
        {
            _gate.Release();
        }

        foreach (var handler in handlers)
        {
            await handler(feedEvent).ConfigureAwait(false);
        }
    }

    private async Task UnsubscribeAsync(Guid communityId, Func<FeedEvent, Task> handler)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_handlers.TryGetValue(communityId, out var list) && list.Remove(handler) && list.Count == 0)
            {
                _handlers.Remove(communityId);
                if (_connection is { State: HubConnectionState.Connected } connection)
                {
                    await connection.InvokeAsync(FeedHubContract.LeaveCommunity, communityId).ConfigureAwait(false);
                }
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogUnavailable(logger, exception.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Realtime feed is not available: {Reason}")]
    private static partial void LogUnavailable(ILogger logger, string reason);

    private sealed class Subscription(FeedEvents owner, Guid communityId, Func<FeedEvent, Task> handler) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => new(owner.UnsubscribeAsync(communityId, handler));
    }
}
