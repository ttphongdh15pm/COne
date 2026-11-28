using COne.Domain.Common;

namespace COne.Domain.Auditing;

/// <summary>
/// Append-only record of who did what (FR-81). Rows are never updated or deleted;
/// the database-level protection is added in CT-102.
/// </summary>
public sealed class AuditLog : Entity
{
    public const int MaxActionLength = 100;
    public const int MaxEntityTypeLength = 100;
    public const int MaxIpAddressLength = 45;

    private AuditLog()
    {
    }

    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>Null for actions performed by the system (jobs).</summary>
    public Guid? ActorId { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string EntityType { get; private set; } = string.Empty;

    public Guid? EntityId { get; private set; }

    public string? IpAddress { get; private set; }

    /// <summary>JSON with the values before and after the change. Never contains secrets or file content.</summary>
    public string? Changes { get; private set; }

    public static AuditLog Record(
        Guid? actorId, string action, string entityType, Guid? entityId, string? ipAddress, string? changesJson, DateTimeOffset now) => new()
        {
            OccurredAt = Guard.Utc(now, nameof(now)),
            ActorId = actorId,
            Action = Guard.Text(action, MaxActionLength, nameof(action)),
            EntityType = Guard.Text(entityType, MaxEntityTypeLength, nameof(entityType)),
            EntityId = entityId,
            IpAddress = Guard.OptionalText(ipAddress, MaxIpAddressLength, nameof(ipAddress)),
            Changes = changesJson,
        };
}
