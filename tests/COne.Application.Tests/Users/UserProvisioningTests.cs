using COne.Application.Users;

namespace COne.Application.Tests.Users;

public sealed class UserProvisioningTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryUserRepository _users = new();

    private UserProvisioning CreateSut(params string[] domains) =>
        new(_users, new EmailDomainPolicy(domains.Length == 0 ? ["tma.com.vn"] : domains), new FixedTimeProvider(Now));

    [Fact]
    public async Task First_sign_in_creates_the_user_from_claims()
    {
        var result = await CreateSut().EnsureUserAsync(new ExternalIdentity("sub-1", "an.nguyen@tma.com.vn", "An Nguyen"), CancellationToken.None);

        result.Status.ShouldBe(ProvisioningStatus.Ready);
        result.User.ShouldNotBeNull();
        result.User.Email.ShouldBe("an.nguyen@tma.com.vn");
        result.User.DisplayName.ShouldBe("An Nguyen");
        result.User.CreatedAt.ShouldBe(Now);
        _users.Users.Count.ShouldBe(1);
        _users.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Next_sign_in_reuses_the_same_user()
    {
        var sut = CreateSut();
        var identity = new ExternalIdentity("sub-1", "an.nguyen@tma.com.vn", "An Nguyen");

        var first = await sut.EnsureUserAsync(identity, CancellationToken.None);
        var second = await sut.EnsureUserAsync(identity, CancellationToken.None);

        second.User.ShouldNotBeNull();
        second.User.Id.ShouldBe(first.User?.Id ?? Guid.Empty);
        _users.Users.Count.ShouldBe(1);
        _users.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_locked_user_is_refused_even_with_a_valid_token_and_comes_back_when_unlocked()
    {
        var sut = CreateSut();
        var identity = new ExternalIdentity("sub-1", "an.nguyen@tma.com.vn", "An Nguyen");
        var user = (await sut.EnsureUserAsync(identity, CancellationToken.None)).User.ShouldNotBeNull();

        user.Lock(Now);
        var locked = await sut.EnsureUserAsync(identity, CancellationToken.None);
        user.Unlock(Now);
        var unlocked = await sut.EnsureUserAsync(identity, CancellationToken.None);

        locked.Status.ShouldBe(ProvisioningStatus.Locked);
        locked.User.ShouldBeNull();
        unlocked.Status.ShouldBe(ProvisioningStatus.Ready);
    }

    [Fact]
    public async Task Sign_in_keeps_the_admin_role_in_step_with_the_token()
    {
        // CT-104: background jobs find the admins through this flag.
        var sut = CreateSut();
        var user = (await sut.EnsureUserAsync(new ExternalIdentity("sub-9", "admin@tma.com.vn", "Admin", IsSystemAdmin: true), CancellationToken.None)).User;
        user.ShouldNotBeNull().IsSystemAdmin.ShouldBeTrue();

        await sut.EnsureUserAsync(new ExternalIdentity("sub-9", "admin@tma.com.vn", "Admin", IsSystemAdmin: true), CancellationToken.None);
        _users.SaveCount.ShouldBe(1);

        await sut.EnsureUserAsync(new ExternalIdentity("sub-9", "admin@tma.com.vn", "Admin"), CancellationToken.None);
        user.IsSystemAdmin.ShouldBeFalse();
        _users.SaveCount.ShouldBe(2);
    }

    [Fact]
    public async Task Email_outside_allowed_domains_is_rejected_and_nothing_is_saved()
    {
        var result = await CreateSut().EnsureUserAsync(new ExternalIdentity("sub-2", "someone@gmail.com", "Someone"), CancellationToken.None);

        result.Status.ShouldBe(ProvisioningStatus.EmailDomainNotAllowed);
        result.User.ShouldBeNull();
        _users.Users.ShouldBeEmpty();
    }

    [Fact]
    public async Task Missing_display_name_falls_back_to_email()
    {
        var result = await CreateSut().EnsureUserAsync(new ExternalIdentity("sub-3", "b@tma.com.vn", " "), CancellationToken.None);

        result.User?.DisplayName.ShouldBe("b@tma.com.vn");
    }

    [Fact]
    public async Task Allowed_domains_come_from_configuration()
    {
        var result = await CreateSut("partner.example").EnsureUserAsync(new ExternalIdentity("sub-4", "x@partner.example", "X"), CancellationToken.None);

        result.Status.ShouldBe(ProvisioningStatus.Ready);
    }
}
