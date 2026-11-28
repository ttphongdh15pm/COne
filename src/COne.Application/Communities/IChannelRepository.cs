using COne.Domain.Communities;

namespace COne.Application.Communities;

/// <summary>Port implemented in Infrastructure.</summary>
public interface IChannelRepository
{
    /// <summary>All channels of a community, archived included, ordered by sort order then name.</summary>
    Task<IReadOnlyList<Channel>> ListAsync(Guid communityId, CancellationToken cancellationToken);

    void Add(Channel channel);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
