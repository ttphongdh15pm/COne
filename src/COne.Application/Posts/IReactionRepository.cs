using COne.Domain.Posts;

namespace COne.Application.Posts;

/// <summary>One emoji on one post or comment: how many, whether the asking user is among them, and some of their names.</summary>
public sealed record ReactionSummary(string Emoji, int Count, bool Mine, IReadOnlyList<string> People);

/// <summary>Port for reactions (CT-071).</summary>
public interface IReactionRepository
{
    /// <summary>Tracked, or null.</summary>
    Task<Reaction?> FindAsync(ReactionTarget targetType, Guid targetId, Guid userId, string emoji, CancellationToken cancellationToken);

    Task<int> CountByUserAsync(ReactionTarget targetType, Guid targetId, Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Summaries per target, emoji in the order they were first used. <paramref name="peoplePerEmoji"/> names are listed,
    /// the asking user first.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<ReactionSummary>>> SummarizeAsync(
        ReactionTarget targetType, IReadOnlyCollection<Guid> targetIds, Guid userId, int peoplePerEmoji, CancellationToken cancellationToken);

    void Add(Reaction reaction);

    void Remove(Reaction reaction);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
