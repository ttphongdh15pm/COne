using COne.Application.Authorization;
using COne.Domain.Users;

namespace COne.Application.Users;

/// <summary>A Keycloak account as the user administration page sees it (CT-013).</summary>
/// <param name="ExternalId">The Keycloak user id, which is the token's <c>sub</c> and <c>users.external_id</c>.</param>
/// <param name="Enabled">False when the account is locked.</param>
/// <param name="IsAdmin">Holds the realm role <c>cone-admin</c>.</param>
public sealed record IdentityAccount(string ExternalId, string Username, string Email, string DisplayName, bool Enabled, bool IsAdmin);

public sealed record IdentityAccountPage(IReadOnlyList<IdentityAccount> Items, int Total);

/// <summary>Thrown when the identity provider cannot be reached or COne has no admin client for it.</summary>
public sealed class IdentityAdminUnavailableException : Exception
{
    public IdentityAdminUnavailableException()
    {
    }

    public IdentityAdminUnavailableException(string message)
        : base(message)
    {
    }

    public IdentityAdminUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Port to the identity provider's administration (Keycloak, CT-013). Keycloak is the source of truth for accounts, whether
/// they are enabled, and the system admin role (TS-6.2). Implemented in Infrastructure; throws
/// <see cref="IdentityAdminUnavailableException"/> when Keycloak cannot be reached.
/// </summary>
public interface IIdentityAdmin
{
    /// <param name="search">Matches username, email and name; null for everyone.</param>
    /// <param name="enabled">Only enabled (true) or disabled (false) accounts; null for both.</param>
    Task<IdentityAccountPage> ListAsync(string? search, bool? enabled, int skip, int take, CancellationToken cancellationToken);

    Task<IdentityAccount?> FindAsync(string externalId, CancellationToken cancellationToken);

    Task SetEnabledAsync(string externalId, bool enabled, CancellationToken cancellationToken);

    /// <summary>Ends every session of the account, so its refresh tokens stop working.</summary>
    Task SignOutEverywhereAsync(string externalId, CancellationToken cancellationToken);

    Task SetAdminAsync(string externalId, bool isAdmin, CancellationToken cancellationToken);
}

public enum UserAdminStatus
{
    Ok = 0,
    Forbidden = 1,
    NotFound = 2,

    /// <summary>An admin may not lock their own account (the user's decision).</summary>
    Self = 3,
}

/// <param name="Local">The COne user, or null when the account never signed in to COne.</param>
public sealed record UserAdminRow(IdentityAccount Account, User? Local);

public sealed record UserAdminPage(IReadOnlyList<UserAdminRow> Items, int Total);

/// <summary>
/// CT-013 (FR-03): system admins list accounts, lock and unlock them, and grant or revoke the Admin role. Locking disables the
/// account in Keycloak, ends its sessions and marks the COne user inactive, so the Api refuses it at once
/// (<see cref="UserProvisioning"/>). The Admin role is changed in Keycloak and reaches the user's token at its next refresh.
/// </summary>
public sealed class UserAdministration(IIdentityAdmin identity, IUserRepository users, TimeProvider timeProvider)
{
    public const int MaxPageSize = 100;

    /// <returns>Null when the user is not a system admin.</returns>
    public async Task<UserAdminPage?> ListAsync(
        CurrentUser user, string? search, bool? locked, int page, int pageSize, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.IsSystemAdmin)
        {
            return null;
        }

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var accounts = await identity.ListAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(), locked is null ? null : !locked, (page - 1) * pageSize, pageSize, cancellationToken)
            .ConfigureAwait(false);
        var local = (await users.ListByExternalIdsAsync([.. accounts.Items.Select(a => a.ExternalId)], cancellationToken).ConfigureAwait(false))
            .ToDictionary(u => u.ExternalId, StringComparer.Ordinal);
        return new UserAdminPage([.. accounts.Items.Select(a => new UserAdminRow(a, local.GetValueOrDefault(a.ExternalId)))], accounts.Total);
    }

    public async Task<UserAdminStatus> SetLockedAsync(CurrentUser user, string externalId, bool locked, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.IsSystemAdmin)
        {
            return UserAdminStatus.Forbidden;
        }

        if (await identity.FindAsync(externalId, cancellationToken).ConfigureAwait(false) is null)
        {
            return UserAdminStatus.NotFound;
        }

        var local = await users.FindByExternalIdAsync(externalId, cancellationToken).ConfigureAwait(false);
        if (locked && local?.Id == user.UserId)
        {
            return UserAdminStatus.Self;
        }

        // Keycloak first: once disabled with its sessions ended, the account cannot get a new token.
        await identity.SetEnabledAsync(externalId, !locked, cancellationToken).ConfigureAwait(false);
        if (locked)
        {
            await identity.SignOutEverywhereAsync(externalId, cancellationToken).ConfigureAwait(false);
        }

        // Then COne: the Api refuses the user's still-valid access token from the next request on.
        if (local is not null)
        {
            if (locked)
            {
                local.Lock(timeProvider.GetUtcNow());
            }
            else
            {
                local.Unlock(timeProvider.GetUtcNow());
            }

            await users.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return UserAdminStatus.Ok;
    }

    public async Task<UserAdminStatus> SetAdminAsync(CurrentUser user, string externalId, bool isAdmin, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.IsSystemAdmin)
        {
            return UserAdminStatus.Forbidden;
        }

        if (await identity.FindAsync(externalId, cancellationToken).ConfigureAwait(false) is null)
        {
            return UserAdminStatus.NotFound;
        }

        // Permission checks read the role from the token, so it applies at the user's next token refresh or sign-in.
        await identity.SetAdminAsync(externalId, isAdmin, cancellationToken).ConfigureAwait(false);
        return UserAdminStatus.Ok;
    }
}
