using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using COne.Application.Users;
using Microsoft.Extensions.Configuration;

namespace COne.Infrastructure.Identity;

/// <summary>
/// IdentityAdmin section (CT-013): how the Api reaches the Keycloak Admin REST API. The client <c>cone-api-admin</c> uses
/// client credentials; its service account holds <c>realm-management</c> roles (deploy/keycloak/README.md). Null when the base
/// address or the secret is missing, for example in tests and tools: the page then answers 503.
/// </summary>
public sealed record IdentityAdminOptions
{
    public const string SectionName = "IdentityAdmin";

    /// <summary>Keycloak's address including its relative path, for example <c>http://auth:8080/auth</c>.</summary>
    public required Uri BaseAddress { get; init; }

    public string Realm { get; init; } = "cone";

    public string ClientId { get; init; } = "cone-api-admin";

    public required string ClientSecret { get; init; }

    public string AdminRole { get; init; } = "cone-admin";

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(15);

    public static IdentityAdminOptions? From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var secret = section["ClientSecret"];
        if (string.IsNullOrWhiteSpace(secret) && section["ClientSecretFile"] is { Length: > 0 } file && File.Exists(file))
        {
            secret = File.ReadAllText(file).Trim();
        }

        if (string.IsNullOrWhiteSpace(secret) || !Uri.TryCreate(section["BaseUrl"], UriKind.Absolute, out var baseAddress))
        {
            return null;
        }

        return new IdentityAdminOptions
        {
            BaseAddress = new Uri(baseAddress.ToString().TrimEnd('/') + "/"),
            Realm = section["Realm"] is { Length: > 0 } realm ? realm : "cone",
            ClientId = section["ClientId"] is { Length: > 0 } clientId ? clientId : "cone-api-admin",
            ClientSecret = secret,
            Timeout = int.TryParse(section["TimeoutSeconds"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) && seconds > 0
                ? TimeSpan.FromSeconds(seconds)
                : TimeSpan.FromSeconds(15),
        };
    }
}

/// <summary>
/// The Keycloak Admin REST API over plain HTTP (CT-013): a standard protocol to an internal service (ADR-0001), no SDK. The
/// service account token is cached until shortly before it expires.
/// </summary>
public sealed class KeycloakIdentityAdmin(IdentityAdminOptions options, HttpClient http, TimeProvider timeProvider) : IIdentityAdmin, IDisposable
{
    // Admins are few; the list marks them from one call.
    private const int MaxAdmins = 1000;

    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _token;
    private DateTimeOffset _tokenExpiresAt;

    private string Admin => $"admin/realms/{Uri.EscapeDataString(options.Realm)}";

    public void Dispose()
    {
        _tokenLock.Dispose();
        http.Dispose();
    }

    public async Task<IdentityAccountPage> ListAsync(string? search, bool? enabled, int skip, int take, CancellationToken cancellationToken)
    {
        // Keycloak 22+ matches the start of a word by default; *term* matches anywhere, as people expect from a search box.
        var term = search?.Replace("*", string.Empty, StringComparison.Ordinal).Replace("\"", string.Empty, StringComparison.Ordinal).Trim();
        var filter = (string.IsNullOrEmpty(term) ? string.Empty : $"&search={Uri.EscapeDataString($"*{term}*")}")
            + (enabled is null ? string.Empty : $"&enabled={(enabled.Value ? "true" : "false")}");

        // /users/count ignores "enabled" when "search" is set: then one extra row tells whether another page follows.
        var probe = !string.IsNullOrEmpty(term) && enabled is not null;
        var users = await GetAsync<List<KeycloakUser>>(
            $"{Admin}/users?briefRepresentation=true&first={skip.ToString(CultureInfo.InvariantCulture)}&max={(probe ? take + 1 : take).ToString(CultureInfo.InvariantCulture)}{filter}",
            cancellationToken).ConfigureAwait(false) ?? [];
        var people = users.Where(u => !u.IsServiceAccount).ToList();
        var total = probe
            ? skip + Math.Min(people.Count, take) + (people.Count > take ? 1 : 0)
            : await GetAsync<int>($"{Admin}/users/count?{filter.TrimStart('&')}", cancellationToken).ConfigureAwait(false);
        var admins = (await GetAsync<List<KeycloakUser>>(
                $"{Admin}/roles/{Uri.EscapeDataString(options.AdminRole)}/users?briefRepresentation=true&first=0&max={MaxAdmins}", cancellationToken)
            .ConfigureAwait(false) ?? []).Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
        return new IdentityAccountPage([.. people.Take(take).Select(u => u.ToAccount(admins.Contains(u.Id)))], total);
    }

    public async Task<IdentityAccount?> FindAsync(string externalId, CancellationToken cancellationToken)
    {
        var user = await GetAsync<KeycloakUser>($"{Admin}/users/{Uri.EscapeDataString(externalId)}", cancellationToken, notFoundIsNull: true)
            .ConfigureAwait(false);
        if (user is null || user.IsServiceAccount)
        {
            return null;
        }

        // Composite: the role may come through a group or another role, as it does in the token.
        var roles = await GetAsync<List<KeycloakRole>>(
                $"{Admin}/users/{Uri.EscapeDataString(externalId)}/role-mappings/realm/composite", cancellationToken)
            .ConfigureAwait(false) ?? [];
        return user.ToAccount(roles.Any(r => string.Equals(r.Name, options.AdminRole, StringComparison.Ordinal)));
    }

    public Task SetEnabledAsync(string externalId, bool enabled, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Put, $"{Admin}/users/{Uri.EscapeDataString(externalId)}", JsonContent.Create(new { enabled }), cancellationToken);

    public Task SignOutEverywhereAsync(string externalId, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Post, $"{Admin}/users/{Uri.EscapeDataString(externalId)}/logout", null, cancellationToken);

    public async Task SetAdminAsync(string externalId, bool isAdmin, CancellationToken cancellationToken)
    {
        var role = await GetAsync<KeycloakRole>($"{Admin}/roles/{Uri.EscapeDataString(options.AdminRole)}", cancellationToken).ConfigureAwait(false)
            ?? throw new IdentityAdminUnavailableException($"The realm role {options.AdminRole} does not exist.");
        await SendAsync(
            isAdmin ? HttpMethod.Post : HttpMethod.Delete,
            $"{Admin}/users/{Uri.EscapeDataString(externalId)}/role-mappings/realm",
            JsonContent.Create(new[] { role }),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken, bool notFoundIsNull = false)
    {
        using var response = await SendCoreAsync(HttpMethod.Get, path, null, cancellationToken).ConfigureAwait(false);
        if (notFoundIsNull && response.StatusCode == HttpStatusCode.NotFound)
        {
            return default;
        }

        EnsureSuccess(response, path);
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken).ConfigureAwait(false);
    }

    // Changes name one account: 404 means it was deleted in the meantime.
    private async Task SendAsync(HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        using var owned = content;
        using var response = await SendCoreAsync(method, path, content, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new IdentityAccountNotFoundException($"Keycloak has no account at {path}.");
        }

        EnsureSuccess(response, path);
    }

    private async Task<HttpResponseMessage> SendCoreAsync(HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Timeout);
        try
        {
            var body = content is null ? null : await content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false);
            var mediaType = content?.Headers.ContentType;
            for (var attempt = 0; ; attempt++)
            {
                var token = await TokenAsync(timeout.Token).ConfigureAwait(false);
                using var request = new HttpRequestMessage(method, new Uri(options.BaseAddress, path));
                if (body is not null)
                {
                    request.Content = new ByteArrayContent(body);
                    request.Content.Headers.ContentType = mediaType;
                }

                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var response = await http.SendAsync(request, timeout.Token).ConfigureAwait(false);

                // A token Keycloak no longer accepts (revoked, or the secret was rotated): fetch a new one once.
                if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
                {
                    response.Dispose();
                    await ForgetTokenAsync(token, timeout.Token).ConfigureAwait(false);
                    continue;
                }

                return response;
            }
        }
        catch (HttpRequestException exception)
        {
            throw new IdentityAdminUnavailableException("Keycloak cannot be reached.", exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new IdentityAdminUnavailableException($"Keycloak did not answer within {options.Timeout}.", exception);
        }
    }

    private async Task ForgetTokenAsync(string token, CancellationToken cancellationToken)
    {
        await _tokenLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_token == token)
            {
                _token = null;
            }
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private async Task<string> TokenAsync(CancellationToken cancellationToken)
    {
        await _tokenLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_token is not null && timeProvider.GetUtcNow() < _tokenExpiresAt)
            {
                return _token;
            }

            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = options.ClientId,
                ["client_secret"] = options.ClientSecret,
            });
            var path = $"realms/{Uri.EscapeDataString(options.Realm)}/protocol/openid-connect/token";
            using var response = await http.PostAsync(new Uri(options.BaseAddress, path), form, cancellationToken).ConfigureAwait(false);
            EnsureSuccess(response, path);
            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken).ConfigureAwait(false);
            if (token?.AccessToken is not { Length: > 0 } accessToken)
            {
                throw new IdentityAdminUnavailableException("Keycloak returned no access token for the admin client.");
            }

            // Renewed 30 seconds early, so a request never leaves with a token about to expire.
            _token = accessToken;
            _tokenExpiresAt = timeProvider.GetUtcNow().AddSeconds(Math.Max(token.ExpiresIn - 30, 0));
            return accessToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    // The path only; never the token or the secret.
    private static void EnsureSuccess(HttpResponseMessage response, string path)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new IdentityAdminUnavailableException(
                $"Keycloak answered {(int)response.StatusCode} to {path.Split('?')[0]}.");
        }
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);

    private sealed record KeycloakRole(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("name")] string Name);

    private sealed record KeycloakUser(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("username")] string? Username,
        [property: JsonPropertyName("email")] string? Email,
        [property: JsonPropertyName("firstName")] string? FirstName,
        [property: JsonPropertyName("lastName")] string? LastName,
        [property: JsonPropertyName("enabled")] bool Enabled)
    {
        // Technical users of clients such as cone-api-admin itself; never shown or changed from COne.
        public bool IsServiceAccount => Username?.StartsWith("service-account-", StringComparison.Ordinal) == true;

        public IdentityAccount ToAccount(bool isAdmin)
        {
            var name = string.Join(' ', new[] { FirstName, LastName }.Where(n => !string.IsNullOrWhiteSpace(n))).Trim();
            var username = Username ?? Email ?? Id;
            return new IdentityAccount(Id, username, Email ?? string.Empty, name.Length > 0 ? name : username, Enabled, isAdmin);
        }
    }
}

/// <summary>When <see cref="IdentityAdminOptions"/> is not configured: every call says Keycloak cannot be reached.</summary>
public sealed class UnavailableIdentityAdmin : IIdentityAdmin
{
    private static Exception Unavailable() => new IdentityAdminUnavailableException("The Keycloak admin client is not configured (IdentityAdmin section).");

    public Task<IdentityAccountPage> ListAsync(string? search, bool? enabled, int skip, int take, CancellationToken cancellationToken) =>
        Task.FromException<IdentityAccountPage>(Unavailable());

    public Task<IdentityAccount?> FindAsync(string externalId, CancellationToken cancellationToken) =>
        Task.FromException<IdentityAccount?>(Unavailable());

    public Task SetEnabledAsync(string externalId, bool enabled, CancellationToken cancellationToken) => Task.FromException(Unavailable());

    public Task SignOutEverywhereAsync(string externalId, CancellationToken cancellationToken) => Task.FromException(Unavailable());

    public Task SetAdminAsync(string externalId, bool isAdmin, CancellationToken cancellationToken) => Task.FromException(Unavailable());
}
