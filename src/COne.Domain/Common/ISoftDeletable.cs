namespace COne.Domain.Common;

/// <summary>Entities that are hidden instead of removed (TS-7.2). EF applies a query filter on DeletedAt.</summary>
public interface ISoftDeletable
{
    DateTimeOffset? DeletedAt { get; }

    void MarkDeleted(DateTimeOffset deletedAt);
}
