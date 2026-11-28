using COne.Domain.Communities;

namespace COne.Domain.Tests.Communities;

public sealed class JoinRequestTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 3, 0, 0, TimeSpan.Zero);

    private static JoinRequest Create() => JoinRequest.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), " Please add me ", Now);

    [Fact]
    public void Approve_makes_a_member()
    {
        var request = Create();
        var moderator = Guid.CreateVersion7();

        var membership = request.Approve(moderator, Now);

        request.Message.ShouldBe("Please add me");
        request.Status.ShouldBe(JoinRequestStatus.Approved);
        request.DecidedBy.ShouldBe(moderator);
        membership.Role.ShouldBe(MembershipRole.Member);
        membership.UserId.ShouldBe(request.UserId);
    }

    [Fact]
    public void A_request_is_decided_once()
    {
        var request = Create();

        request.Reject(Guid.CreateVersion7(), Now);

        request.Status.ShouldBe(JoinRequestStatus.Rejected);
        Should.Throw<InvalidOperationException>(() => request.Approve(Guid.CreateVersion7(), Now));
    }

    [Fact]
    public void Message_is_limited()
    {
        Should.Throw<ArgumentException>(() =>
            JoinRequest.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), new string('x', JoinRequest.MaxMessageLength + 1), Now));
    }
}
