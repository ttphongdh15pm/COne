using COne.Domain.Common;

namespace COne.Domain.Communities;

/// <summary>FR-12. One row per user per community.</summary>
public sealed class Membership : Entity
{
    private Membership()
    {
    }

    public Guid CommunityId { get; private set; }

    public Guid UserId { get; private set; }

    public MembershipRole Role { get; private set; }

    /// <summary>Guests lose access at this time (CT-011).</summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public static Membership Create(Guid communityId, Guid userId, MembershipRole role, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        if (role == MembershipRole.Guest && expiresAt is null)
        {
            throw new ArgumentException("Guest memberships must have an expiry date.", nameof(expiresAt));
        }

        if (expiresAt is { } expiry && expiry <= now)
        {
            throw new ArgumentException("Expiry must be in the future.", nameof(expiresAt));
        }

        return new Membership
        {
            CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
            UserId = Guard.NotEmpty(userId, nameof(userId)),
            Role = role,
            ExpiresAt = expiresAt is { } e ? Guard.Utc(e, nameof(expiresAt)) : null,
            JoinedAt = Guard.Utc(now, nameof(now)),
        };
    }

    public bool IsActiveAt(DateTimeOffset now) => ExpiresAt is null || ExpiresAt > now;
}
