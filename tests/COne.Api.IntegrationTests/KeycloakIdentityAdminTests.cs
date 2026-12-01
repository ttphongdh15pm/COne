using System.Net;
using System.Text;
using COne.Application.Users;
using COne.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;

namespace COne.Api.IntegrationTests;

/// <summary>The Keycloak Admin REST API client (CT-013) against a fake HTTP handler: no Docker needed.</summary>
public sealed class KeycloakIdentityAdminTests
{
    private const string UserId = "4f1c2d3e-0000-4000-8000-000000000001";

    private static readonly IdentityAdminOptions Options = new()
    {
        BaseAddress = new Uri("http://auth.test/auth/"),
        ClientSecret = "admin-secret",
    };

    private sealed class Handler(Func<HttpRequestMessage, string?, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Path, string? Body, string? Auth)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Method, request.RequestUri?.PathAndQuery ?? string.Empty, body, request.Headers.Authorization?.ToString()));
            return respond(request, body);
        }
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Keycloak(HttpRequestMessage request, string? body)
    {
        const string Users = "/auth/admin/realms/cone/users";
        var path = request.RequestUri?.AbsolutePath ?? string.Empty;
        var get = request.Method == HttpMethod.Get;
        if (path == "/auth/realms/cone/protocol/openid-connect/token")
        {
            return Json("""{"access_token":"service-token","expires_in":300}""");
        }

        if (path == Users)
        {
            return Json(
                "[" + $$"""{"id":"{{UserId}}","username":"lan","email":"lan@tma.com.vn","firstName":"Lan","lastName":"Pham","enabled":false}"""
                + "," + """{"id":"other","username":"binh","email":"binh@tma.com.vn","enabled":true}"""
                + "," + """{"id":"svc","username":"service-account-cone-api-admin","enabled":true}""" + "]");
        }

        if (path == Users + "/count")
        {
            return Json("7");
        }

        if (path == "/auth/admin/realms/cone/roles/cone-admin/users")
        {
            return Json($$"""[{"id":"{{UserId}}","username":"lan"}]""");
        }

        if (path == "/auth/admin/realms/cone/roles/cone-admin")
        {
            return Json("""{"id":"role-1","name":"cone-admin"}""");
        }

        if (get && path == $"{Users}/{UserId}")
        {
            return Json($$"""{"id":"{{UserId}}","username":"lan","email":"lan@tma.com.vn","enabled":true}""");
        }

        if (get && path == $"{Users}/{UserId}/role-mappings/realm/composite")
        {
            return Json("""[{"id":"role-0","name":"default-roles-cone"},{"id":"role-1","name":"cone-admin"}]""");
        }

        if (get && path == $"{Users}/svc")
        {
            return Json("""{"id":"svc","username":"service-account-cone-api-admin","enabled":true}""");
        }

        return path == $"{Users}/missing" ? new HttpResponseMessage(HttpStatusCode.NotFound) : new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    private static (KeycloakIdentityAdmin Admin, Handler Handler) Create(Func<HttpRequestMessage, string?, HttpResponseMessage>? respond = null)
    {
        var handler = new Handler(respond ?? Keycloak);
        return (new KeycloakIdentityAdmin(Options, new HttpClient(handler), TimeProvider.System), handler);
    }

    [Fact]
    public async Task ListAsync_pages_filters_marks_admins_and_hides_service_accounts()
    {
        var (admin, handler) = Create();
        using var owned = admin;

        var page = await admin.ListAsync(null, enabled: false, skip: 25, take: 25, CancellationToken.None);

        page.Total.ShouldBe(7);
        page.Items.Count.ShouldBe(2);
        var lan = page.Items[0];
        lan.DisplayName.ShouldBe("Lan Pham");
        lan.Enabled.ShouldBeFalse();
        lan.IsAdmin.ShouldBeTrue();
        page.Items[1].DisplayName.ShouldBe("binh");
        page.Items[1].IsAdmin.ShouldBeFalse();

        handler.Requests[0].Path.ShouldBe("/auth/realms/cone/protocol/openid-connect/token");
        handler.Requests[0].Body.ShouldNotBeNull().ShouldContain("grant_type=client_credentials");
        handler.Requests[0].Body.ShouldNotBeNull().ShouldContain("client_id=cone-api-admin");
        handler.Requests[1].Path.ShouldBe("/auth/admin/realms/cone/users?briefRepresentation=true&first=25&max=25&enabled=false");
        handler.Requests[1].Auth.ShouldBe("Bearer service-token");
        handler.Requests[2].Path.ShouldBe("/auth/admin/realms/cone/users/count?enabled=false");

        // The service token is reused while it is valid.
        await admin.ListAsync(null, null, 0, 25, CancellationToken.None);
        handler.Requests.Count(r => r.Path.Contains("openid-connect/token", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task ListAsync_searches_anywhere_and_probes_the_next_page_when_also_filtering()
    {
        var (admin, handler) = Create();
        using var owned = admin;

        var page = await admin.ListAsync("lan *pham", enabled: false, skip: 0, take: 1, CancellationToken.None);

        handler.Requests[1].Path.ShouldBe("/auth/admin/realms/cone/users?briefRepresentation=true&first=0&max=2&search=%2Alan%20pham%2A&enabled=false");
        handler.Requests.ShouldNotContain(r => r.Path.Contains("/count", StringComparison.Ordinal));
        page.Items.ShouldHaveSingleItem().DisplayName.ShouldBe("Lan Pham");
        page.Total.ShouldBe(2); // One more row exists, so the pager offers a next page.
    }

    [Fact]
    public async Task A_rejected_token_is_renewed_once_and_a_missing_account_is_reported()
    {
        var tokens = 0;
        var (admin, handler) = Create((request, body) =>
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.EndsWith("/token", StringComparison.Ordinal))
            {
                tokens++;
                return Json($$"""{"access_token":"token-{{tokens}}","expires_in":300}""");
            }

            if (request.Headers.Authorization?.Parameter == "token-1")
            {
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }

            return path.EndsWith("/gone", StringComparison.Ordinal) ? new HttpResponseMessage(HttpStatusCode.NotFound) : Keycloak(request, body);
        });
        using var owned = admin;

        await admin.SetEnabledAsync(UserId, true, CancellationToken.None);
        await Should.ThrowAsync<IdentityAccountNotFoundException>(() => admin.SetEnabledAsync("gone", false, CancellationToken.None));

        tokens.ShouldBe(2);
        handler.Requests.Single(r => r.Method == HttpMethod.Put && r.Auth == "Bearer token-2" && r.Path.EndsWith(UserId, StringComparison.Ordinal))
            .Body.ShouldBe("""{"enabled":true}""");
    }

    [Fact]
    public async Task The_service_token_is_renewed_shortly_before_it_expires()
    {
        var clock = new ManualClock(new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero));
        var handler = new Handler(Keycloak);
        using var admin = new KeycloakIdentityAdmin(Options, new HttpClient(handler), clock);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => admin.SetEnabledAsync(UserId, true, CancellationToken.None)));
        clock.Now = clock.Now.AddSeconds(269);
        await admin.SetEnabledAsync(UserId, true, CancellationToken.None);
        handler.Requests.Count(r => r.Path.EndsWith("/token", StringComparison.Ordinal)).ShouldBe(1);

        clock.Now = clock.Now.AddSeconds(2); // 300 s lifetime, renewed 30 s early.
        await admin.SetEnabledAsync(UserId, true, CancellationToken.None);
        handler.Requests.Count(r => r.Path.EndsWith("/token", StringComparison.Ordinal)).ShouldBe(2);
    }

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task Locking_and_the_admin_role_send_the_right_calls()
    {
        var (admin, handler) = Create();
        using var owned = admin;

        await admin.SetEnabledAsync(UserId, enabled: false, CancellationToken.None);
        await admin.SignOutEverywhereAsync(UserId, CancellationToken.None);
        await admin.SetAdminAsync(UserId, isAdmin: true, CancellationToken.None);
        await admin.SetAdminAsync(UserId, isAdmin: false, CancellationToken.None);

        var calls = handler.Requests.Where(r => !r.Path.Contains("openid-connect/token", StringComparison.Ordinal)).ToList();
        calls[0].ShouldBe((HttpMethod.Put, $"/auth/admin/realms/cone/users/{UserId}", """{"enabled":false}""", "Bearer service-token"));
        calls[1].Method.ShouldBe(HttpMethod.Post);
        calls[1].Path.ShouldBe($"/auth/admin/realms/cone/users/{UserId}/logout");
        calls[3].Method.ShouldBe(HttpMethod.Post);
        calls[3].Path.ShouldBe($"/auth/admin/realms/cone/users/{UserId}/role-mappings/realm");
        calls[3].Body.ShouldBe("""[{"id":"role-1","name":"cone-admin"}]""");
        calls[5].Method.ShouldBe(HttpMethod.Delete);
        calls[5].Path.ShouldBe($"/auth/admin/realms/cone/users/{UserId}/role-mappings/realm");
    }

    [Fact]
    public async Task FindAsync_reads_the_account_and_its_roles_and_missing_is_null()
    {
        var (admin, _) = Create();
        using var owned = admin;

        var found = (await admin.FindAsync(UserId, CancellationToken.None)).ShouldNotBeNull();
        found.IsAdmin.ShouldBeTrue();
        found.Enabled.ShouldBeTrue();
        (await admin.FindAsync("missing", CancellationToken.None)).ShouldBeNull();
        (await admin.FindAsync("svc", CancellationToken.None)).ShouldBeNull(); // A service account cannot be locked from COne.
    }

    [Fact]
    public async Task Errors_and_an_unreachable_keycloak_become_unavailable_without_the_secret()
    {
        var (failing, _) = Create((request, _) => request.RequestUri?.AbsolutePath.EndsWith("/token", StringComparison.Ordinal) == true
            ? Json("""{"access_token":"t","expires_in":300}""")
            : new HttpResponseMessage(HttpStatusCode.Forbidden));
        using var a = failing;
        var error = await Should.ThrowAsync<IdentityAdminUnavailableException>(() => failing.SetEnabledAsync(UserId, true, CancellationToken.None));
        error.Message.ShouldContain("403");
        error.Message.ShouldNotContain("admin-secret");

        var (down, _) = Create((_, _) => throw new HttpRequestException("connection refused"));
        using var b = down;
        await Should.ThrowAsync<IdentityAdminUnavailableException>(() => down.ListAsync(null, null, 0, 10, CancellationToken.None));
    }

    [Fact]
    public void Options_need_an_address_and_a_secret()
    {
        IdentityAdminOptions.From(new ConfigurationBuilder().Build()).ShouldBeNull();
        IdentityAdminOptions.From(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["IdentityAdmin:BaseUrl"] = "http://auth:8080/auth",
        }).Build()).ShouldBeNull();

        var options = IdentityAdminOptions.From(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["IdentityAdmin:BaseUrl"] = "http://auth:8080/auth",
            ["IdentityAdmin:ClientSecret"] = "s",
        }).Build()).ShouldNotBeNull();
        options.BaseAddress.ShouldBe(new Uri("http://auth:8080/auth/"));
        options.ClientId.ShouldBe("cone-api-admin");
        options.Realm.ShouldBe("cone");
    }
}
