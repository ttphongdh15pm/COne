namespace COne.Contracts.Communities;

/// <summary>Stored name of the channel every community starts with; clients show a translated label.</summary>
public static class ChannelNames
{
    public const string Default = "General";
}

public sealed record ChannelResponse(Guid Id, string Name, bool IsDefault, bool MembersCanPost, int SortOrder, bool IsArchived);

public sealed record CreateChannelRequest(string Name, bool MembersCanPost);

public sealed record UpdateChannelRequest(string Name, bool MembersCanPost);

/// <summary>Every channel of the community, in the new order.</summary>
public sealed record ReorderChannelsRequest(IReadOnlyList<Guid> ChannelIds);
