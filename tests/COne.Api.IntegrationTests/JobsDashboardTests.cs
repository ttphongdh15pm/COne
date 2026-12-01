using System.Net;
using System.Security.Claims;
using COne.Api.Jobs;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace COne.Api.IntegrationTests;

/// <summary>The Hangfire dashboard is for system admins only (CT-006).</summary>
[Trait("Category", "Integration")]
public sealed class JobsDashboardTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private HttpClient Browser() => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task Anonymous_visitors_are_sent_to_sign_in()
    {
        using var browser = Browser();

        using var response = await browser.GetAsync(new Uri(JobsDashboard.Path, UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldStartWith(ApiFactory.OpsAuthorizationEndpoint);
    }

    [Fact]
    public async Task A_bearer_token_does_not_open_the_dashboard_even_for_an_admin()
    {
        using var admin = Browser();
        admin.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", TestTokens.Create($"sub-{Guid.NewGuid():N}", "admin@tma.com.vn", "Admin", "cone-admin"));

        using var response = await admin.GetAsync(new Uri(JobsDashboard.Path, UriKind.Relative));

        // The dashboard only reads its own cookie: the admin is sent to sign in instead.
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldStartWith(ApiFactory.OpsAuthorizationEndpoint);
    }

    [Fact]
    public async Task Only_signed_in_admins_pass_the_policy()
    {
        using var scope = factory.Services.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var admin = new ClaimsPrincipal(new ClaimsIdentity([new Claim(JobsDashboard.AdminClaim, "true")], JobsDashboard.CookieScheme));
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "someone")], JobsDashboard.CookieScheme));

        (await authorization.AuthorizeAsync(admin, null, JobsDashboard.Policy)).Succeeded.ShouldBeTrue();
        (await authorization.AuthorizeAsync(user, null, JobsDashboard.Policy)).Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task A_locked_admin_loses_the_dashboard_cookie_on_the_next_request()
    {
        var subject = Guid.NewGuid().ToString("D");
        using (var api = factory.CreateClientFor(subject, $"{subject}@tma.com.vn", "Ops Admin", "cone-admin"))
        {
            (await api.GetAsync(new Uri("/api/me", UriKind.Relative))).EnsureSuccessStatusCode();
        }

        (await ValidateAsync(subject)).ShouldBeTrue();

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<COne.Infrastructure.Persistence.AppDbContext>().Users
                .Where(u => u.ExternalId == subject)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.IsActive, false));
        }

        (await ValidateAsync(subject)).ShouldBeFalse();
        (await ValidateAsync("never-signed-in")).ShouldBeFalse();
    }

    // Runs the dashboard cookie's validation as the cookie handler does on each request; false when it rejects.
    private async Task<bool> ValidateAsync(string subject)
    {
        using var scope = factory.Services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(JobsDashboard.CookieScheme);
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", subject), new Claim(JobsDashboard.AdminClaim, "true")], JobsDashboard.CookieScheme));
        var context = new CookieValidatePrincipalContext(
            http,
            new AuthenticationScheme(JobsDashboard.CookieScheme, null, typeof(CookieAuthenticationHandler)),
            options,
            new AuthenticationTicket(principal, JobsDashboard.CookieScheme));

        await options.Events.ValidatePrincipal(context);
        return context.Principal is not null;
    }

    [Fact]
    public void Admin_is_read_from_the_access_tokens_realm_roles()
    {
        JobsDashboard.IsAdmin(TestTokens.Create("sub-a", "a@tma.com.vn", "A", "cone-admin")).ShouldBeTrue();
        JobsDashboard.IsAdmin(TestTokens.Create("sub-b", "b@tma.com.vn", "B", "other-role")).ShouldBeFalse();
        JobsDashboard.IsAdmin(TestTokens.Create("sub-c", "c@tma.com.vn", "C")).ShouldBeFalse();
        JobsDashboard.IsAdmin(null).ShouldBeFalse();
    }

    [Fact]
    public void Sign_in_comes_back_under_ops()
    {
        var options = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(JobsDashboard.OidcScheme);

        options.CallbackPath.Value.ShouldBe("/ops/signin-oidc");
        options.UsePkce.ShouldBeTrue();
    }
}
