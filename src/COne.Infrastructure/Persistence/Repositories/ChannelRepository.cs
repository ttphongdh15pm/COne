using COne.Application.Communities;
using COne.Domain.Communities;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class ChannelRepository(AppDbContext context) : IChannelRepository
{
    public async Task<IReadOnlyList<Channel>> ListAsync(Guid communityId, CancellationToken cancellationToken) =>
        await context.Channels
            .Where(c => c.CommunityId == communityId)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

    public void Add(Channel channel) => context.Channels.Add(channel);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
