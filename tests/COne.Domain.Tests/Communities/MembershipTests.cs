using COne.Domain.Communities;

namespace COne.Domain.Tests.Communities;

public sealed class MembershipTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Guest_membership_requires_an_expiry()
    {
        Should.Throw<ArgumentException>(() =>
            Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), MembershipRole.Guest, expiresAt: null, Now));
    }

    [Fact]
    public void Expiry_must_be_in_the_future()
    {
        Should.Throw<ArgumentException>(() =>
            Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), MembershipRole.Guest, Now.AddMinutes(-1), Now));
    }

    [Fact]
    public void Guest_is_inactive_after_expiry()
    {
        var membership = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), MembershipRole.Guest, Now.AddDays(7), Now);

        membership.IsActiveAt(Now.AddDays(6)).ShouldBeTrue();
        membership.IsActiveAt(Now.AddDays(7)).ShouldBeFalse();
    }

    [Fact]
    public void Member_without_expiry_stays_active()
    {
        var membership = Membership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), MembershipRole.Member, expiresAt: null, Now);

        membership.IsActiveAt(Now.AddYears(5)).ShouldBeTrue();
    }

    [Fact]
    public void Create_rejects_empty_ids()
    {
        Should.Throw<ArgumentException>(() => Membership.Create(Guid.Empty, Guid.CreateVersion7(), MembershipRole.Member, null, Now));
    }
}
