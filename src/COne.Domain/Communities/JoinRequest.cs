using COne.Domain.Common;

namespace COne.Domain.Communities;

public enum JoinRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
}

/// <summary>FR-12: a user asks to join a private community; an owner or moderator approves or rejects it.</summary>
public sealed class JoinRequest : Entity
{
    public const int MaxMessageLength = 500;

    private JoinRequest()
    {
    }

    public Guid CommunityId { get; private set; }

    public Guid UserId { get; private set; }

    public string? Message { get; private set; }

    public JoinRequestStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public static JoinRequest Create(Guid communityId, Guid userId, string? message, DateTimeOffset now) => new()
    {
        CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
        UserId = Guard.NotEmpty(userId, nameof(userId)),
        Message = Guard.OptionalText(message, MaxMessageLength, nameof(message)),
        Status = JoinRequestStatus.Pending,
        CreatedAt = Guard.Utc(now, nameof(now)),
    };

    /// <summary>Approved requests become a member (not a guest) membership.</summary>
    public Membership Approve(Guid decidedBy, DateTimeOffset now)
    {
        Decide(JoinRequestStatus.Approved, decidedBy, now);
        return Membership.Create(CommunityId, UserId, MembershipRole.Member, expiresAt: null, now);
    }

    public void Reject(Guid decidedBy, DateTimeOffset now) => Decide(JoinRequestStatus.Rejected, decidedBy, now);

    private void Decide(JoinRequestStatus status, Guid decidedBy, DateTimeOffset now)
    {
        if (Status != JoinRequestStatus.Pending)
        {
            throw new InvalidOperationException("This request has already been decided.");
        }

        Status = status;
        DecidedBy = Guard.NotEmpty(decidedBy, nameof(decidedBy));
        DecidedAt = Guard.Utc(now, nameof(now));
    }
}
