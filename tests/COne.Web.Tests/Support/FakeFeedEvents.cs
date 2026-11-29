using COne.Contracts.Posts;
using COne.Web.Api;

namespace COne.Web.Tests.Support;

/// <summary>Feed events the test raises by hand.</summary>
internal sealed class FakeFeedEvents : IFeedEvents
{
    private readonly List<(Guid CommunityId, Func<FeedEvent, Task> Handler)> _subscriptions = [];

    public IReadOnlyList<Guid> Subscribed => [.. _subscriptions.Select(s => s.CommunityId)];

    public Task<IAsyncDisposable> SubscribeAsync(Guid communityId, Func<FeedEvent, Task> handler, CancellationToken cancellationToken)
    {
        var entry = (communityId, handler);
        _subscriptions.Add(entry);
        return Task.FromResult<IAsyncDisposable>(new Subscription(() => _subscriptions.Remove(entry)));
    }

    public async Task RaiseAsync(FeedEvent feedEvent)
    {
        foreach (var (communityId, handler) in _subscriptions.ToList())
        {
            if (communityId == feedEvent.CommunityId)
            {
                await handler(feedEvent);
            }
        }
    }

    private sealed class Subscription(Action dispose) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            dispose();
            return ValueTask.CompletedTask;
        }
    }
}
