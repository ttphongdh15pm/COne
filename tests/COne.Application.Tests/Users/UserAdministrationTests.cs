using COne.Application.Authorization;
using COne.Application.Users;
using COne.Domain.Users;

namespace COne.Application.Tests.Users;

public sealed class UserAdministrationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryUserRepository _users = new();
    private readonly RecordingIdentityAdmin _identity = new();

    private UserAdministration CreateSut() => new(_identity, _users, new FixedTimeProvider(Now));

    private User Local(string externalId)
    {
        var user = User.Create(externalId, $"{externalId}@tma.com.vn", externalId, Now);
        _users.Add(user);
        _identity.Accounts[externalId] = new IdentityAccount(externalId, externalId, user.Email, externalId, true, false);
        return user;
    }

    [Fact]
    public async Task SetLockedAsync_disables_signs_out_and_deactivates_then_unlock_restores()
    {
        var admin = Local("admin");
        var member = Local("member");
        var current = new CurrentUser(admin.Id, IsSystemAdmin: true);

        (await CreateSut().SetLockedAsync(current, "member", locked: true, CancellationToken.None)).ShouldBe(UserAdminStatus.Ok);
        member.IsActive.ShouldBeFalse();
        _identity.Calls.ShouldBe(["disable:member", "logout:member"]);

        (await CreateSut().SetLockedAsync(current, "member", locked: false, CancellationToken.None)).ShouldBe(UserAdminStatus.Ok);
        member.IsActive.ShouldBeTrue();
        _identity.Calls.Last().ShouldBe("enable:member");
    }

    [Fact]
    public async Task A_lock_that_fails_half_way_has_already_cut_the_user_off_and_can_be_repeated()
    {
        var admin = Local("admin");
        var member = Local("member");
        var current = new CurrentUser(admin.Id, IsSystemAdmin: true);
        _identity.FailOn = "logout";

        await Should.ThrowAsync<IdentityAdminUnavailableException>(() => CreateSut().SetLockedAsync(current, "member", true, CancellationToken.None));
        member.IsActive.ShouldBeFalse(); // Fails closed: COne refuses the user before Keycloak is touched.

        _identity.FailOn = null;
        (await CreateSut().SetLockedAsync(current, "member", true, CancellationToken.None)).ShouldBe(UserAdminStatus.Ok);
        _identity.Calls.ShouldBe(["disable:member", "disable:member", "logout:member"]);
    }

    [Fact]
    public async Task An_unlock_that_fails_in_keycloak_keeps_the_user_locked_in_cone()
    {
        var admin = Local("admin");
        var member = Local("member");
        member.Lock(Now);
        _identity.FailOn = "enable";

        await Should.ThrowAsync<IdentityAdminUnavailableException>(
            () => CreateSut().SetLockedAsync(new CurrentUser(admin.Id, true), "member", false, CancellationToken.None));

        member.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Admins_cannot_lock_themselves_and_others_cannot_administer()
    {
        var admin = Local("admin");
        var member = Local("member");

        (await CreateSut().SetLockedAsync(new CurrentUser(admin.Id, true), "admin", true, CancellationToken.None)).ShouldBe(UserAdminStatus.Self);
        (await CreateSut().SetLockedAsync(new CurrentUser(member.Id, false), "admin", true, CancellationToken.None)).ShouldBe(UserAdminStatus.Forbidden);
        (await CreateSut().SetAdminAsync(new CurrentUser(member.Id, false), "member", true, CancellationToken.None)).ShouldBe(UserAdminStatus.Forbidden);
        (await CreateSut().ListAsync(new CurrentUser(member.Id, false), null, null, 1, 25, CancellationToken.None)).ShouldBeNull();
        (await CreateSut().SetAdminAsync(new CurrentUser(admin.Id, true), "nobody", true, CancellationToken.None)).ShouldBe(UserAdminStatus.NotFound);
        _identity.Calls.ShouldBeEmpty();
        admin.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task ListAsync_joins_accounts_with_their_cone_users()
    {
        var admin = Local("admin");
        _identity.Accounts["new"] = new IdentityAccount("new", "new", "new@tma.com.vn", "New", true, false);

        var page = (await CreateSut().ListAsync(new CurrentUser(admin.Id, true), "  ", locked: true, page: 2, pageSize: 500, CancellationToken.None))
            .ShouldNotBeNull();

        _identity.LastList.ShouldBe((null, false, UserAdministration.MaxPageSize, UserAdministration.MaxPageSize));
        page.Items.Single(r => r.Account.ExternalId == "admin").Local.ShouldNotBeNull();
        page.Items.Single(r => r.Account.ExternalId == "new").Local.ShouldBeNull();
    }

    private sealed class RecordingIdentityAdmin : IIdentityAdmin
    {
        public Dictionary<string, IdentityAccount> Accounts { get; } = [];

        public List<string> Calls { get; } = [];

        public (string? Search, bool? Enabled, int Skip, int Take) LastList { get; private set; }

        /// <summary>The call ("disable", "enable", "logout") that throws as if Keycloak went down.</summary>
        public string? FailOn { get; set; }

        public Task<IdentityAccountPage> ListAsync(string? search, bool? enabled, int skip, int take, CancellationToken cancellationToken)
        {
            LastList = (search, enabled, skip, take);
            return Task.FromResult(new IdentityAccountPage([.. Accounts.Values], Accounts.Count));
        }

        public Task<IdentityAccount?> FindAsync(string externalId, CancellationToken cancellationToken) =>
            Task.FromResult(Accounts.GetValueOrDefault(externalId));

        public Task SetEnabledAsync(string externalId, bool enabled, CancellationToken cancellationToken) =>
            Record(enabled ? "enable" : "disable", externalId);

        public Task SignOutEverywhereAsync(string externalId, CancellationToken cancellationToken) => Record("logout", externalId);

        private Task Record(string call, string externalId)
        {
            if (FailOn == call)
            {
                throw new IdentityAdminUnavailableException("Keycloak is down (test).");
            }

            Calls.Add($"{call}:{externalId}");
            return Task.CompletedTask;
        }

        public Task SetAdminAsync(string externalId, bool isAdmin, CancellationToken cancellationToken)
        {
            Calls.Add($"{(isAdmin ? "grant" : "revoke")}:{externalId}");
            return Task.CompletedTask;
        }
    }
}
