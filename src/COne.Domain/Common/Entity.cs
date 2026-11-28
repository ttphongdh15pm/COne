namespace COne.Domain.Common;

/// <summary>Base type for aggregates and entities. Ids are UUID v7 so they sort by creation time.</summary>
public abstract class Entity
{
    public Guid Id { get; protected init; } = Guid.CreateVersion7();
}
