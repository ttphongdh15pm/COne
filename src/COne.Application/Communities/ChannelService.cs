using COne.Domain.Communities;

namespace COne.Application.Communities;

public enum ChannelStatus
{
    Ok = 0,
    NotFound = 1,
    DuplicateName = 2,
    CannotArchiveDefault = 3,
    Invalid = 4,
}

public sealed record ChannelOutcome(ChannelStatus Status, Channel? Channel = null);

/// <summary>Channels inside a community (FR-11, CT-021). The Api filter checks ManageChannels before every change.</summary>
public sealed class ChannelService(IChannelRepository channels, TimeProvider timeProvider)
{
    public Task<IReadOnlyList<Channel>> ListAsync(Guid communityId, CancellationToken cancellationToken) =>
        channels.ListAsync(communityId, cancellationToken);

    public async Task<ChannelOutcome> CreateAsync(Guid communityId, string name, bool membersCanPost, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > Channel.MaxNameLength)
        {
            return new ChannelOutcome(ChannelStatus.Invalid);
        }

        var existing = await channels.ListAsync(communityId, cancellationToken).ConfigureAwait(false);
        if (NameTaken(existing, name, exceptId: null))
        {
            return new ChannelOutcome(ChannelStatus.DuplicateName);
        }

        // New channels go to the end of the list.
        var sortOrder = existing.Count == 0 ? 0 : existing.Max(c => c.SortOrder) + 1;
        var channel = Channel.Create(communityId, name, isDefault: false, membersCanPost, sortOrder, timeProvider.GetUtcNow());
        channels.Add(channel);
        await channels.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new ChannelOutcome(ChannelStatus.Ok, channel);
    }

    /// <summary>Rename and choose who may post: moderators only, or every member.</summary>
    public async Task<ChannelOutcome> UpdateAsync(
        Guid communityId, Guid channelId, string name, bool membersCanPost, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > Channel.MaxNameLength)
        {
            return new ChannelOutcome(ChannelStatus.Invalid);
        }

        var existing = await channels.ListAsync(communityId, cancellationToken).ConfigureAwait(false);
        var channel = existing.FirstOrDefault(c => c.Id == channelId);
        if (channel is null)
        {
            return new ChannelOutcome(ChannelStatus.NotFound);
        }

        if (NameTaken(existing, name, exceptId: channelId))
        {
            return new ChannelOutcome(ChannelStatus.DuplicateName);
        }

        channel.Rename(name);
        channel.SetMembersCanPost(membersCanPost);
        await channels.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new ChannelOutcome(ChannelStatus.Ok, channel);
    }

    public async Task<ChannelOutcome> SetArchivedAsync(Guid communityId, Guid channelId, bool archived, CancellationToken cancellationToken)
    {
        var channel = (await channels.ListAsync(communityId, cancellationToken).ConfigureAwait(false)).FirstOrDefault(c => c.Id == channelId);
        if (channel is null)
        {
            return new ChannelOutcome(ChannelStatus.NotFound);
        }

        if (archived && channel.IsDefault)
        {
            return new ChannelOutcome(ChannelStatus.CannotArchiveDefault, channel);
        }

        if (archived)
        {
            channel.Archive();
        }
        else
        {
            channel.Restore();
        }

        await channels.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new ChannelOutcome(ChannelStatus.Ok, channel);
    }

    /// <summary>The new order must list every channel of the community exactly once.</summary>
    public async Task<IReadOnlyList<Channel>?> ReorderAsync(
        Guid communityId, IReadOnlyList<Guid> orderedChannelIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orderedChannelIds);
        var existing = await channels.ListAsync(communityId, cancellationToken).ConfigureAwait(false);
        if (orderedChannelIds.Count != existing.Count
            || orderedChannelIds.Distinct().Count() != existing.Count
            || !existing.All(c => orderedChannelIds.Contains(c.Id)))
        {
            return null;
        }

        var byId = existing.ToDictionary(c => c.Id);
        for (var i = 0; i < orderedChannelIds.Count; i++)
        {
            byId[orderedChannelIds[i]].MoveTo(i);
        }

        await channels.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return [.. orderedChannelIds.Select(id => byId[id])];
    }

    // Archived channels keep their names, so they count too (the database index is on every channel).
    private static bool NameTaken(IEnumerable<Channel> existing, string name, Guid? exceptId) =>
        existing.Any(c => c.Id != exceptId && string.Equals(c.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
}
