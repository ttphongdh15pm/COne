using COne.Domain.Common;

namespace COne.Domain.Communities;

/// <summary>FR-11.</summary>
public sealed class Channel : Entity
{
    public const int MaxNameLength = 100;
    /// <summary>Stored name of the default channel; the desktop app shows a translated label.</summary>
    public const string DefaultName = "General";

    private Channel()
    {
    }

    public Guid CommunityId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Every community has exactly one default channel.</summary>
    public bool IsDefault { get; private set; }

    /// <summary>When false, only moderators and owners can post (CT-021).</summary>
    public bool MembersCanPost { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsArchived { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Owners and moderators switch posting by members on or off (CT-011, ManageChannels).</summary>
    public void SetMembersCanPost(bool membersCanPost) => MembersCanPost = membersCanPost;

    /// <summary>FR-11: owners and moderators rename channels; names are unique within a community.</summary>
    public void Rename(string name) => Name = Guard.Text(name, MaxNameLength, nameof(name));

    public void MoveTo(int sortOrder)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sortOrder);
        SortOrder = sortOrder;
    }

    /// <summary>Archived channels stay readable but are hidden from posting. The default channel cannot be archived.</summary>
    public void Archive()
    {
        if (IsDefault)
        {
            throw new InvalidOperationException("The default channel cannot be archived.");
        }

        IsArchived = true;
    }

    public void Restore() => IsArchived = false;

    public static Channel Create(Guid communityId, string name, bool isDefault, bool membersCanPost, int sortOrder, DateTimeOffset now) => new()
    {
        CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
        Name = Guard.Text(name, MaxNameLength, nameof(name)),
        IsDefault = isDefault,
        MembersCanPost = membersCanPost,
        SortOrder = sortOrder,
        CreatedAt = Guard.Utc(now, nameof(now)),
    };
}
