using COne.Domain.Common;

namespace COne.Domain.Documents;

/// <summary>FR-31: folders nest up to 5 levels (checked by the use case, CT-051).</summary>
public sealed class Folder : Entity
{
    public const int MaxNameLength = 200;

    private Folder()
    {
    }

    public Guid CommunityId { get; private set; }

    /// <summary>Null for a root folder.</summary>
    public Guid? ParentId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static Folder Create(Guid communityId, Guid? parentId, string name, DateTimeOffset now) => new()
    {
        CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
        ParentId = parentId is { } p ? Guard.NotEmpty(p, nameof(parentId)) : null,
        Name = Guard.Text(name, MaxNameLength, nameof(name)),
        CreatedAt = Guard.Utc(now, nameof(now)),
    };
}
