using System.Security.Claims;
using System.Text.Json;
using COne.Application.Authorization;
using COne.Application.Users;

namespace COne.Api.Authorization;

/// <summary>Maps the token to the local user. Runs the same provisioning and email-domain check as GET /api/me.</summary>
public sealed class CurrentUserResolver(UserProvisioning provisioning)
{
    /// <summary>Keycloak realm role that grants system administration (TS-6.2).</summary>
    public const string AdminRole = "cone-admin";

    /// <summary>Problem type of the 401 a locked account gets (CT-013); the web then sends the user to sign in again.</summary>
    public const string AccountLockedType = "https://cone/errors/account-locked";

    public async Task<CurrentUser?> ResolveAsync(ClaimsPrincipal principal, CancellationToken cancellationToken) =>
        (await ResolveWithStatusAsync(principal, cancellationToken).ConfigureAwait(false)).User;

    /// <summary>The user, or why there is none.</summary>
    public async Task<(CurrentUser? User, ProvisioningStatus Status)> ResolveWithStatusAsync(
        ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(principal);
        var subject = principal.FindFirstValue("sub");
        var email = principal.FindFirstValue("email");
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(email))
        {
            return (null, ProvisioningStatus.EmailDomainNotAllowed);
        }

        var name = principal.FindFirstValue("name") ?? principal.FindFirstValue("preferred_username") ?? email;
        var isAdmin = IsSystemAdmin(principal);
        var result = await provisioning.EnsureUserAsync(new ExternalIdentity(subject, email, name, isAdmin), cancellationToken).ConfigureAwait(false);
        return result is { Status: ProvisioningStatus.Ready, User: { } user }
            ? (new CurrentUser(user.Id, isAdmin), ProvisioningStatus.Ready)
            : (null, result.Status);
    }

    /// <summary>The answer for a request without a current user: 401 when the account is locked, else 403.</summary>
    public static IResult Rejected(ProvisioningStatus status) => status == ProvisioningStatus.Locked
        ? Results.Problem(title: "Your account is locked.", statusCode: StatusCodes.Status401Unauthorized, type: AccountLockedType)
        : Results.Problem(title: "Your account may not use this application.", statusCode: StatusCodes.Status403Forbidden);

    /// <summary>Keycloak puts realm roles in the "realm_access" claim: {"roles":["cone-admin", ...]}.</summary>
    internal static bool IsSystemAdmin(ClaimsPrincipal principal)
    {
        foreach (var claim in principal.FindAll("realm_access"))
        {
            try
            {
                using var document = JsonDocument.Parse(claim.Value);
                if (document.RootElement.TryGetProperty("roles", out var roles)
                    && roles.ValueKind == JsonValueKind.Array
                    && roles.EnumerateArray().Any(r => r.ValueKind == JsonValueKind.String && r.GetString() == AdminRole))
                {
                    return true;
                }
            }
            catch (JsonException)
            {
                // A malformed claim grants nothing.
            }
        }

        return false;
    }
}
