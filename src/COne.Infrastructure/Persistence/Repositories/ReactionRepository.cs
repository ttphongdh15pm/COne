using COne.Application.Posts;
using COne.Domain.Posts;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class ReactionRepository(AppDbContext context) : IReactionRepository
{
    public Task<Reaction?> FindAsync(ReactionTarget targetType, Guid targetId, Guid userId, string emoji, CancellationToken cancellationToken) =>
        context.Reactions.FirstOrDefaultAsync(
            r => r.TargetType == targetType && r.TargetId == targetId && r.UserId == userId && r.Emoji == emoji, cancellationToken);

    public Task<int> CountByUserAsync(ReactionTarget targetType, Guid targetId, Guid userId, CancellationToken cancellationToken) =>
        context.Reactions.CountAsync(r => r.TargetType == targetType && r.TargetId == targetId && r.UserId == userId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<ReactionSummary>>> SummarizeAsync(
        ReactionTarget targetType, IReadOnlyCollection<Guid> targetIds, Guid userId, int peoplePerEmoji, CancellationToken cancellationToken)
    {
        if (targetIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<ReactionSummary>>();
        }

        // A page of posts or one post's comments: small enough to group in memory.
        var rows = await (
                from reaction in context.Reactions.AsNoTracking()
                join user in context.Users.AsNoTracking() on reaction.UserId equals user.Id
                where reaction.TargetType == targetType && targetIds.Contains(reaction.TargetId)
                orderby reaction.CreatedAt, reaction.Id
                select new { reaction.TargetId, reaction.Emoji, reaction.UserId, user.DisplayName })
            .ToListAsync(cancellationToken);

        return rows.GroupBy(r => r.TargetId).ToDictionary(
            target => target.Key,
            target => (IReadOnlyList<ReactionSummary>)[.. target.GroupBy(r => r.Emoji).Select(emoji => new ReactionSummary(
                emoji.Key,
                emoji.Count(),
                emoji.Any(r => r.UserId == userId),
                [.. emoji.OrderBy(r => r.UserId == userId ? 0 : 1).Take(peoplePerEmoji).Select(r => r.DisplayName)]))]);
    }

    public void Add(Reaction reaction) => context.Reactions.Add(reaction);

    public void Remove(Reaction reaction) => context.Reactions.Remove(reaction);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
