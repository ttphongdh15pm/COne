using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using COne.Application.Users;
using COne.Infrastructure.Identity;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace COne.Api.IntegrationTests;

/// <summary>
/// CT-013 against a real Keycloak (same image and realm file as deploy/): proves the realm import gives cone-api-admin the
/// roles it needs, and checks the admin API's query behaviour the fake handler cannot (infix search, the enabled filter,
/// service accounts, partial updates, role mappings).
/// </summary>
[Trait("Category", "Integration")]
public sealed class KeycloakAdminContainerTests : IAsyncLifetime
{
    private const int Port = 8080;
    private const string ClientSecret = "test-admin-client-secret";

    private readonly IContainer _keycloak = new ContainerBuilder("quay.io/keycloak/keycloak:26.3")
        .WithCommand("start-dev", "--http-relative-path=/auth", "--import-realm")
        .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
        .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", "admin")
        .WithEnvironment("CONE_SITE_URL", "http://localhost")
        .WithEnvironment("CONE_WEB_CLIENT_SECRET", "test-web-secret")
        .WithEnvironment("CONE_API_ADMIN_CLIENT_SECRET", ClientSecret)
        .WithBindMount(RealmFile(), "/opt/keycloak/data/import/cone-realm.json", AccessMode.ReadOnly)
        .WithPortBinding(Port, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(Port).ForPath("/auth/realms/cone")))
        .Build();

    private Uri BaseAddress => new($"http://{_keycloak.Hostname}:{_keycloak.GetMappedPublicPort(Port)}/auth/");

    public Task InitializeAsync() => _keycloak.StartAsync();

    public Task DisposeAsync() => _keycloak.DisposeAsync().AsTask();

    // deploy/keycloak/import/cone-realm.json, found by walking up from the test output folder.
    private static string RealmFile()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "deploy", "keycloak", "import", "cone-realm.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("deploy/keycloak/import/cone-realm.json not found above the test folder.");
    }

    // Test accounts are created with Keycloak's bootstrap admin, as a person would in the console.
    private async Task<string> CreateUserAsync(HttpClient http, string username, string firstName, string lastName)
    {
        using var token = await http.PostAsync(
            new Uri(BaseAddress, "realms/master/protocol/openid-connect/token"),
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"] = "admin-cli",
                ["username"] = "admin",
                ["password"] = "admin",
            }));
        token.EnsureSuccessStatusCode();
        var accessToken = (await token.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("access_token").GetString();

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(BaseAddress, "admin/realms/cone/users"))
        {
            Content = JsonContent.Create(new
            {
                username,
                email = $"{username}@tma.com.vn",
                firstName,
                lastName,
                enabled = true,
                emailVerified = true,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var created = await http.SendAsync(request);
        created.EnsureSuccessStatusCode();
        return created.Headers.Location.ShouldNotBeNull().Segments[^1];
    }

    [Fact]
    public async Task The_admin_client_from_the_realm_file_lists_locks_and_grants_admin()
    {
        using var http = new HttpClient();
        var lan = await CreateUserAsync(http, "lan.pham", "Lan", "Pham");
        var binh = await CreateUserAsync(http, "binh.tran", "Binh", "Tran");
        using var admin = new KeycloakIdentityAdmin(
            new IdentityAdminOptions { BaseAddress = BaseAddress, ClientSecret = ClientSecret }, new HttpClient(), TimeProvider.System);

        // Everyone, without the service account of cone-api-admin itself.
        var all = await admin.ListAsync(null, null, 0, 100, CancellationToken.None);
        all.Items.Select(a => a.Username).ShouldBe(["binh.tran", "lan.pham"], ignoreOrder: true);
        all.Total.ShouldBe(2);

        // Search matches inside a word, not only at its start.
        (await admin.ListAsync("ham", null, 0, 100, CancellationToken.None)).Items.ShouldHaveSingleItem().ExternalId.ShouldBe(lan);

        // Locking: a partial update keeps the rest of the account; the filter and the search with a filter agree.
        await admin.SetEnabledAsync(lan, enabled: false, CancellationToken.None);
        await admin.SignOutEverywhereAsync(lan, CancellationToken.None);
        var locked = (await admin.FindAsync(lan, CancellationToken.None)).ShouldNotBeNull();
        locked.Enabled.ShouldBeFalse();
        locked.Email.ShouldBe("lan.pham@tma.com.vn");
        locked.DisplayName.ShouldBe("Lan Pham");
        (await admin.ListAsync(null, false, 0, 100, CancellationToken.None)).Items.ShouldHaveSingleItem().ExternalId.ShouldBe(lan);
        (await admin.ListAsync(null, true, 0, 100, CancellationToken.None)).Items.ShouldHaveSingleItem().ExternalId.ShouldBe(binh);
        var lockedSearch = await admin.ListAsync("ran", false, 0, 100, CancellationToken.None);
        lockedSearch.Items.ShouldBeEmpty();
        lockedSearch.Total.ShouldBe(0);

        // The Admin role, as the token would carry it.
        await admin.SetAdminAsync(binh, isAdmin: true, CancellationToken.None);
        (await admin.FindAsync(binh, CancellationToken.None)).ShouldNotBeNull().IsAdmin.ShouldBeTrue();
        (await admin.ListAsync("binh", null, 0, 100, CancellationToken.None)).Items.ShouldHaveSingleItem().IsAdmin.ShouldBeTrue();
        await admin.SetAdminAsync(binh, isAdmin: false, CancellationToken.None);
        (await admin.FindAsync(binh, CancellationToken.None)).ShouldNotBeNull().IsAdmin.ShouldBeFalse();

        (await admin.FindAsync(Guid.NewGuid().ToString("D"), CancellationToken.None)).ShouldBeNull();
        await Should.ThrowAsync<IdentityAccountNotFoundException>(
            () => admin.SetEnabledAsync(Guid.NewGuid().ToString("D"), false, CancellationToken.None));
    }
}
