using COne.Domain.Posts;

namespace COne.Application.Posts;

/// <summary>
/// Tells connected clients that a published post appeared, changed or went away (CT-030). The Api implements it with
/// SignalR; hosts without clients (the Worker, tests) use a no-op. Never called for drafts.
/// </summary>
public interface IPostNotifier
{
    Task PublishedAsync(Post post, CancellationToken cancellationToken);

    Task UpdatedAsync(Post post, CancellationToken cancellationToken);

    Task DeletedAsync(Post post, CancellationToken cancellationToken);

    /// <summary>Comments of the post changed (CT-070). Hosts without clients ignore it.</summary>
    Task CommentsChangedAsync(Post post, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Reactions on the post itself changed (CT-071).</summary>
    Task ReactionsChangedAsync(Post post, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class NullPostNotifier : IPostNotifier
{
    public Task PublishedAsync(Post post, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task UpdatedAsync(Post post, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task DeletedAsync(Post post, CancellationToken cancellationToken) => Task.CompletedTask;
}
