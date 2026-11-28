using COne.Domain.Common;

namespace COne.Domain.Communities;

public enum InvitationStatus
{
    Pending = 0,
    Accepted = 1,
    Declined = 2,
    Cancelled = 3,
}

/// <summary>
/// FR-12, CT-022: an owner or moderator invites a user who already has an account, with a chosen role.
/// The invitee sees it in the app and accepts or declines it; nothing is sent by email.
/// </summary>
public sealed class Invitation : Entity
{
    private Invitation()
    {
    }

    public Guid CommunityId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid InvitedBy { get; private set; }

    public MembershipRole Role { get; private set; }

    /// <summary>Required for guests; the membership expires then.</summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    public InvitationStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RespondedAt { get; private set; }

    public static Invitation Create(
        Guid communityId, Guid userId, Guid invitedBy, MembershipRole role, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        MembershipRules.CheckExpiry(role, expiresAt, now);
        return new Invitation
        {
            CommunityId = Guard.NotEmpty(communityId, nameof(communityId)),
            UserId = Guard.NotEmpty(userId, nameof(userId)),
            InvitedBy = Guard.NotEmpty(invitedBy, nameof(invitedBy)),
            Role = role,
            ExpiresAt = role == MembershipRole.Guest ? expiresAt : null,
            Status = InvitationStatus.Pending,
            CreatedAt = Guard.Utc(now, nameof(now)),
        };
    }

    /// <summary>A guest invitation whose access date has passed can no longer be accepted.</summary>
    public bool CanBeAcceptedAt(DateTimeOffset now) => Status == InvitationStatus.Pending && (ExpiresAt is null || ExpiresAt > now);

    public Membership Accept(DateTimeOffset now)
    {
        if (!CanBeAcceptedAt(now))
        {
            throw new InvalidOperationException("This invitation can no longer be accepted.");
        }

        Status = InvitationStatus.Accepted;
        RespondedAt = Guard.Utc(now, nameof(now));
        return Membership.Create(CommunityId, UserId, Role, ExpiresAt, now);
    }

    public void Decline(DateTimeOffset now) => Close(InvitationStatus.Declined, now);

    public void Cancel(DateTimeOffset now) => Close(InvitationStatus.Cancelled, now);

    private void Close(InvitationStatus status, DateTimeOffset now)
    {
        if (Status != InvitationStatus.Pending)
        {
            throw new InvalidOperationException("This invitation is no longer pending.");
        }

        Status = status;
        RespondedAt = Guard.Utc(now, nameof(now));
    }
}
