using System.Net;
using Bunit;
using COne.Contracts.Users;
using COne.Web.Api;
using COne.Web.Authentication;
using COne.Web.Components.Layout;
using COne.Web.Components.Pages;
using COne.Web.Components.Pages.Admin;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using COne.Web.Tests.Support;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Admin;

/// <summary>CT-013: the user administration page, the admin link and the locked-account message.</summary>
public sealed class UserAdministrationTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly TestCulture _culture = new("en");

    public UserAdministrationTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
        _context.Services.AddSingleton<IConeApiClient>(_api);
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    private static AdminUserResponse User(
        string name, string status = UserStatuses.Active, bool admin = false, bool signedIn = true, bool self = false) =>
        new(Guid.NewGuid().ToString("D"), name.ToLowerInvariant(), $"{name.ToLowerInvariant().Replace(' ', '.')}@tma.com.vn", name, status, admin, signedIn, self);

    [Fact]
    public void Users_page_lists_accounts_with_status_role_and_first_sign_in()
    {
        var lan = User("Lan Pham", admin: true, self: true);
        var binh = User("Binh Tran", UserStatuses.Locked);
        var chi = User("Chi Nguyen", signedIn: false);
        _api.AdminUsers.AddRange([lan, binh, chi]);

        var page = _context.Render<Users>();

        page.WaitForAssertion(() => page.FindAll(".admin-user").Count.ShouldBe(3));
        page.Find($"#user-{lan.Id}").TextContent.ShouldContain("You");
        page.Find($"#user-{lan.Id} .user-admin").TextContent.ShouldContain("Admin");
        page.FindAll($"#user-{lan.Id} .user-lock").ShouldBeEmpty(); // Nobody locks themselves.
        page.Find($"#user-{binh.Id} .user-status").TextContent.ShouldContain("Locked");
        page.Find($"#user-{binh.Id} .user-unlock");
        page.Find($"#user-{chi.Id} .user-never").TextContent.ShouldContain("Never signed in");
    }

    [Fact]
    public void Users_page_searches_and_filters_by_status()
    {
        _api.AdminUsers.AddRange([User("Lan Pham"), User("Binh Tran", UserStatuses.Locked)]);
        var page = _context.Render<Users>();
        page.WaitForAssertion(() => page.FindAll(".admin-user").Count.ShouldBe(2));

        page.Find("#status-locked").Click();
        page.WaitForAssertion(() => page.FindAll(".admin-user").ShouldHaveSingleItem().TextContent.ShouldContain("Binh"));
        page.Find("#status-locked").GetAttribute("aria-pressed").ShouldBe("true");

        page.Find("#status-all").Click();
        page.Find("#user-search").Change("lan");

        page.WaitForAssertion(() => page.FindAll(".admin-user").ShouldHaveSingleItem().TextContent.ShouldContain("Lan"));
        _api.UserQueries.ShouldBe([(null, null, 1), (null, UserStatuses.Locked, 1), (null, null, 1), ("lan", null, 1)]);
    }

    [Fact]
    public void Locking_unlocking_and_the_admin_role_are_sent_and_the_list_reloads()
    {
        var binh = User("Binh Tran");
        _api.AdminUsers.Add(binh);
        var page = _context.Render<Users>();
        page.WaitForAssertion(() => page.Find($"#user-{binh.Id} .user-lock"));

        page.Find($"#user-{binh.Id} .user-lock").Click();
        page.WaitForAssertion(() => page.Find($"#user-{binh.Id} .user-unlock"));
        page.Find("#users-message").TextContent.ShouldContain("Saved");

        page.Find($"#user-{binh.Id} .user-admin-toggle").Click();
        page.WaitForAssertion(() => page.Find($"#user-{binh.Id} .user-admin"));

        page.Find($"#user-{binh.Id} .user-unlock").Click();
        page.WaitForAssertion(() => page.Find($"#user-{binh.Id} .user-lock"));
        _api.UserChanges.ShouldBe([$"lock:{binh.Id}", $"grant:{binh.Id}", $"unlock:{binh.Id}"]);
    }

    [Fact]
    public void Users_page_explains_a_refused_change()
    {
        var binh = User("Binh Tran");
        _api.AdminUsers.Add(binh);
        _api.UserChangeStatus = HttpStatusCode.ServiceUnavailable;
        var page = _context.Render<Users>();
        page.WaitForAssertion(() => page.Find($"#user-{binh.Id} .user-lock"));

        page.Find($"#user-{binh.Id} .user-lock").Click();

        page.WaitForAssertion(() => page.Find("#users-message").TextContent.ShouldContain("not reachable"));
        page.Find($"#user-{binh.Id} .user-status").TextContent.ShouldContain("Active");
    }

    [Fact]
    public void A_partly_locked_account_offers_both_buttons_to_repair_it()
    {
        var binh = User("Binh Tran", UserStatuses.Locked) with { PartlyLocked = true };
        _api.AdminUsers.Add(binh);

        var page = _context.Render<Users>();

        page.WaitForAssertion(() => page.Find($"#user-{binh.Id} .user-partly"));
        page.Find($"#user-{binh.Id} .user-lock");
        page.Find($"#user-{binh.Id} .user-unlock");
    }

    [Fact]
    public void Users_page_says_when_nothing_matches()
    {
        var page = _context.Render<Users>();

        page.WaitForAssertion(() => page.Find("#users-empty").TextContent.ShouldContain("No accounts match"));
    }

    [Fact]
    public void The_user_menu_links_admins_to_the_page()
    {
        _context.Services.AddSingleton<AntiforgeryStateProvider>(new NoAntiforgery());
        var auth = _context.AddAuthorization();
        auth.SetAuthorized("Lan Pham");
        auth.SetClaims(new System.Security.Claims.Claim("name", "Lan Pham"));
        _context.Render<UserMenu>().FindAll("#admin-users-link").ShouldBeEmpty();

        auth.SetClaims(new System.Security.Claims.Claim("name", "Lan Pham"), new System.Security.Claims.Claim(WebAuthentication.AdminClaim, "true"));

        _context.Render<UserMenu>().Find("#admin-users-link").GetAttribute("href").ShouldBe("admin/users");
    }

    [Fact]
    public void The_denied_page_says_the_account_is_locked()
    {
        _context.Services.GetRequiredService<NavigationManager>().NavigateTo($"account/denied?reason={nameof(SignInStatus.AccountLocked)}");

        var page = _context.Render<AccessDenied>();

        page.Markup.ShouldContain("Your account is locked");
    }

    private sealed class NoAntiforgery : AntiforgeryStateProvider
    {
        public override AntiforgeryRequestToken? GetAntiforgeryToken() => null;
    }
}
