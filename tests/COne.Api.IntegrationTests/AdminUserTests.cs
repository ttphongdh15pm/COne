using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Users;
using COne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace COne.Api.IntegrationTests;

/// <summary>User administration (CT-013, FR-03) against a real database, with Keycloak replaced by <see cref="FakeIdentityAdmin"/>.</summary>
[Trait("Category", "Integration")]
public sealed class AdminUserTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    // A Keycloak-like account: the id is a UUID, used as the token's sub.
    private (HttpClient Client, string Id) Account(string name, bool admin = false)
    {
        var id = Guid.NewGuid().ToString("D");
        var email = $"{name.ToLowerInvariant().Replace(' ', '.')}.{id[..8]}@tma.com.vn";
        factory.Identities.Add(id, email, name, isAdmin: admin);
        var client = factory.CreateClientFor(id, email, name, admin ? ["cone-admin"] : []);
        return (client, id);
    }

    private static async Task<PagedResponse<AdminUserResponse>> ListAsync(HttpClient admin, string query)
    {
        using var response = await admin.GetAsync(Url($"/api/admin/users?{query}"));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PagedResponse<AdminUserResponse>>()).ShouldNotBeNull();
    }

    [Fact]
    public async Task Admins_list_every_account_search_and_filter_by_status()
    {
        var (admin, adminId) = Account("Admin Lan", admin: true);
        var (member, _) = Account("Binh Tran");
        var never = Account("Chi Never").Id;
        var locked = Account("Dung Locked").Id;
        (await admin.GetAsync(Url("/api/me"))).EnsureSuccessStatusCode();
        (await member.GetAsync(Url("/api/me"))).EnsureSuccessStatusCode();
        factory.Identities.Accounts[locked] = factory.Identities.Accounts[locked] with { Enabled = false };

        var binh = (await ListAsync(admin, "search=binh")).Items.ShouldHaveSingleItem();
        binh.DisplayName.ShouldBe("Binh Tran");
        binh.Status.ShouldBe(UserStatuses.Active);
        binh.HasSignedIn.ShouldBeTrue();
        binh.IsAdmin.ShouldBeFalse();
        (await ListAsync(admin, "search=never")).Items.ShouldHaveSingleItem().HasSignedIn.ShouldBeFalse();
        var self = (await ListAsync(admin, "search=admin%20lan")).Items.ShouldHaveSingleItem();
        self.IsSelf.ShouldBeTrue();
        self.IsAdmin.ShouldBeTrue();
        self.Id.ShouldBe(adminId);

        var lockedOnly = await ListAsync(admin, "status=Locked&pageSize=100");
        lockedOnly.Items.ShouldContain(u => u.Id == locked);
        lockedOnly.Items.ShouldAllBe(u => u.Status == UserStatuses.Locked);
        (await ListAsync(admin, "status=Active&pageSize=100")).Items.ShouldNotContain(u => u.Id == locked);
        (await ListAsync(admin, "pageSize=100")).Items.ShouldContain(u => u.Id == never);
        (await admin.GetAsync(Url("/api/admin/users?status=Gone"))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Only_system_admins_manage_users()
    {
        var (member, _) = Account("Plain Member");
        var target = Account("Target User").Id;

        (await member.GetAsync(Url("/api/admin/users"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.PutAsync(Url($"/api/admin/users/{target}/locked"), null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.PutAsync(Url($"/api/admin/users/{target}/admin"), null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        factory.Identities.Calls.ShouldNotContain(c => c.EndsWith(target, StringComparison.Ordinal));

        using var anonymous = factory.CreateClient();
        (await anonymous.GetAsync(Url("/api/admin/users"))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Locking_disables_the_account_ends_its_sessions_and_refuses_its_token_at_once()
    {
        var (admin, _) = Account("Admin Hoa", admin: true);
        var (member, memberId) = Account("Khanh Member");
        (await member.GetAsync(Url("/api/communities"))).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await admin.PutAsync(Url($"/api/admin/users/{memberId}/locked"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        factory.Identities.Calls.ShouldContain($"disable:{memberId}");
        factory.Identities.Calls.ShouldContain($"logout:{memberId}");
        using (var refused = await member.GetAsync(Url("/api/communities")))
        {
            // The access token is still valid, but the Api answers 401 so the web signs the user out.
            refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await refused.Content.ReadAsStringAsync()).ShouldContain("account-locked");
        }

        using (var me = await member.GetAsync(Url("/api/me")))
        {
            me.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await me.Content.ReadAsStringAsync()).ShouldContain("account-locked");
        }

        (await ListAsync(admin, "search=khanh")).Items.ShouldHaveSingleItem().Status.ShouldBe(UserStatuses.Locked);

        (await admin.DeleteAsync(Url($"/api/admin/users/{memberId}/locked"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        factory.Identities.Calls.ShouldContain($"enable:{memberId}");
        (await member.GetAsync(Url("/api/communities"))).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var scope = factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(u => u.ExternalId == memberId)).IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task An_account_that_never_signed_in_can_be_locked_and_admins_cannot_lock_themselves()
    {
        var (admin, adminId) = Account("Admin Minh", admin: true);
        (await admin.GetAsync(Url("/api/me"))).EnsureSuccessStatusCode();
        var never = Account("New Person").Id;

        (await admin.PutAsync(Url($"/api/admin/users/{never}/locked"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        factory.Identities.Accounts[never].Enabled.ShouldBeFalse();

        (await admin.PutAsync(Url($"/api/admin/users/{adminId}/locked"), null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        factory.Identities.Accounts[adminId].Enabled.ShouldBeTrue();
        (await admin.PutAsync(Url($"/api/admin/users/{Guid.NewGuid()}/locked"), null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Admins_grant_and_revoke_the_admin_role_in_keycloak()
    {
        var (admin, _) = Account("Admin Nga", admin: true);
        var target = Account("Phuong Next Admin").Id;

        (await admin.PutAsync(Url($"/api/admin/users/{target}/admin"), null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        factory.Identities.Accounts[target].IsAdmin.ShouldBeTrue();
        (await ListAsync(admin, "search=phuong")).Items.ShouldHaveSingleItem().IsAdmin.ShouldBeTrue();

        (await admin.DeleteAsync(Url($"/api/admin/users/{target}/admin"))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        factory.Identities.Accounts[target].IsAdmin.ShouldBeFalse();
        factory.Identities.Calls.ShouldContain($"grant:{target}");
        factory.Identities.Calls.ShouldContain($"revoke:{target}");
    }

    [Fact]
    public async Task Keycloak_down_answers_503()
    {
        var (admin, _) = Account("Admin Quang", admin: true);
        var target = Account("Someone Else").Id;
        factory.Identities.Down = true;
        try
        {
            (await admin.GetAsync(Url("/api/admin/users"))).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            (await admin.PutAsync(Url($"/api/admin/users/{target}/locked"), null)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        }
        finally
        {
            factory.Identities.Down = false;
        }
    }

    [Fact]
    public async Task Me_says_whether_the_user_is_an_admin()
    {
        var (admin, _) = Account("Admin Son", admin: true);
        var (member, _) = Account("Tam Member");

        (await admin.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull().IsSystemAdmin.ShouldBeTrue();
        (await member.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull().IsSystemAdmin.ShouldBeFalse();
    }
}
