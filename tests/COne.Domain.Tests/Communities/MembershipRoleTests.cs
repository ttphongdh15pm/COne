using COne.Domain.Communities;

namespace COne.Domain.Tests.Communities;

public sealed class MembershipRoleTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ChangeRole_sets_and_clears_the_guest_expiry()
    {
        var membership = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), MembershipRole.Member, null, Now);

        membership.ChangeRole(MembershipRole.Guest, Now.AddDays(3), Now);
        membership.Role.ShouldBe(MembershipRole.Guest);
        membership.ExpiresAt.ShouldBe(Now.AddDays(3));

        membership.ChangeRole(MembershipRole.Moderator, null, Now);
        membership.Role.ShouldBe(MembershipRole.Moderator);
        membership.ExpiresAt.ShouldBeNull();
    }

    [Fact]
    public void ChangeRole_to_guest_needs_an_expiry()
    {
        var membership = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), MembershipRole.Member, null, Now);

        Should.Throw<ArgumentException>(() => membership.ChangeRole(MembershipRole.Guest, null, Now));
    }

    [Theory]
    [InlineData(MembershipRole.Owner, MembershipRole.Owner, true)]
    [InlineData(MembershipRole.Owner, MembershipRole.Moderator, true)]
    [InlineData(MembershipRole.Moderator, MembershipRole.Member, true)]
    [InlineData(MembershipRole.Moderator, MembershipRole.Guest, true)]
    [InlineData(MembershipRole.Moderator, MembershipRole.Moderator, false)]
    [InlineData(MembershipRole.Moderator, MembershipRole.Owner, false)]
    [InlineData(MembershipRole.Member, MembershipRole.Member, false)]
    public void CanAssignRole_follows_the_inviters_role(MembershipRole actor, MembershipRole role, bool expected)
    {
        PermissionMatrix.CanAssignRole(actor, role).ShouldBe(expected);
    }
}
