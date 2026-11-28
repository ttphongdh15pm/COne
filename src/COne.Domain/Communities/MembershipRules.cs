namespace COne.Domain.Communities;

internal static class MembershipRules
{
    /// <summary>Guests need a future expiry date (CT-011); other roles never expire.</summary>
    public static void CheckExpiry(MembershipRole role, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        if (role == MembershipRole.Guest && expiresAt is null)
        {
            throw new ArgumentException("Guest memberships must have an expiry date.", nameof(expiresAt));
        }

        if (role == MembershipRole.Guest && expiresAt is { } expiry && expiry <= now)
        {
            throw new ArgumentException("Expiry must be in the future.", nameof(expiresAt));
        }

        if (expiresAt is { } value && value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamps must be in UTC.", nameof(expiresAt));
        }
    }
}
