using COne.Domain.Communities;

namespace COne.Domain.Tests.Communities;

public sealed class InvitationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 3, 0, 0, TimeSpan.Zero);
    private static readonly Guid CommunityId = Guid.CreateVersion7();
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly Guid InviterId = Guid.CreateVersion7();

    [Fact]
    public void Accept_creates_a_membership_with_the_chosen_role()
    {
        var invitation = Invitation.Create(CommunityId, UserId, InviterId, MembershipRole.Moderator, null, Now);

        var membership = invitation.Accept(Now.AddHours(1));

        invitation.Status.ShouldBe(InvitationStatus.Accepted);
        membership.Role.ShouldBe(MembershipRole.Moderator);
        membership.UserId.ShouldBe(UserId);
        membership.ExpiresAt.ShouldBeNull();
    }

    [Fact]
    public void Guest_invitations_need_a_future_expiry_and_keep_it()
    {
        Should.Throw<ArgumentException>(() => Invitation.Create(CommunityId, UserId, InviterId, MembershipRole.Guest, null, Now));
        Should.Throw<ArgumentException>(() => Invitation.Create(CommunityId, UserId, InviterId, MembershipRole.Guest, Now, Now));

        var invitation = Invitation.Create(CommunityId, UserId, InviterId, MembershipRole.Guest, Now.AddDays(7), Now);
        invitation.Accept(Now).ExpiresAt.ShouldBe(Now.AddDays(7));
    }

    [Fact]
    public void Expired_guest_invitation_cannot_be_accepted()
    {
        var invitation = Invitation.Create(CommunityId, UserId, InviterId, MembershipRole.Guest, Now.AddDays(1), Now);

        invitation.CanBeAcceptedAt(Now.AddDays(2)).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => invitation.Accept(Now.AddDays(2)));
    }

    [Fact]
    public void Closed_invitations_cannot_change_again()
    {
        var invitation = Invitation.Create(CommunityId, UserId, InviterId, MembershipRole.Member, null, Now);

        invitation.Decline(Now);

        invitation.Status.ShouldBe(InvitationStatus.Declined);
        Should.Throw<InvalidOperationException>(() => invitation.Accept(Now));
        Should.Throw<InvalidOperationException>(() => invitation.Cancel(Now));
    }
}
