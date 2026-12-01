using COne.Application.Authorization;
using COne.Domain.Users;

namespace COne.Application.Users;

/// <summary>A Keycloak account as the user administration page sees it (CT-013).</summary>
/// <param name="ExternalId">The Keycloak user id, which is the token's <c>sub</c> and <c>users.external_id</c>.</param>
/// <param name="Enabled">False when the account is locked.</param>
/// <param name="IsAdmin">Holds the realm role <c>cone-admin</c>.</param>
public sealed record IdentityAccount(string ExternalId, string Username, string Email, string DisplayName, bool Enabled, bool IsAdmin);

public sealed record IdentityAccountPage(IReadOnlyList<IdentityAccount> Items, int Total);

/// <summary>Thrown when the account disappeared from the identity provider between reading and changing it.</summary>
public sealed class IdentityAccountNotFoundException : Exception
{
    public IdentityAccountNotFoundException()
    {
    }

    public IdentityAccountNotFoundException(string message)
        : base(message)
    {
    }

    public IdentityAccountNotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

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
/// <see cref="IdentityAdminUnavailableException"/> when Keycloak cannot be reached and
/// <see cref="IdentityAccountNotFoundException"/> when a change targets an account that is gone. Service accounts (technical
/// clients) are never listed or found, so nobody can lock COne's own admin client.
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

    // Keeps (page - 1) * pageSize inside an int.
    private const int MaxPage = int.MaxValue / MaxPageSize;

    /// <returns>Null when the user is not a system admin.</returns>
    public async Task<UserAdminPage?> ListAsync(
        CurrentUser user, string? search, bool? locked, int page, int pageSize, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.IsSystemAdmin)
        {
            return null;
        }

        page = Math.Clamp(page, 1, MaxPage);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var accounts = await identity.ListAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(), locked is null ? null : !locked, (page - 1) * pageSize, pageSize, cancellationToken)
            .ConfigureAwait(false);
        var local = (await users.ListByExternalIdsAsync([.. accounts.Items.Select(a => a.ExternalId)], cancellationToken).ConfigureAwait(false))
            .ToDictionary(u => u.ExternalId, StringComparer.Ordinal);
        return new UserAdminPage([.. accounts.Items.Select(a => new UserAdminRow(a, local.GetValueOrDefault(a.ExternalId)))], accounts.Total);
    }

    // FR-03: locking cuts the person off at once; unlocking gives the account back.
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

        // Both sides are written every time, so repeating a lock or unlock repairs one that failed half-way. The order
        // fails closed: COne refuses the user before Keycloak is touched, and accepts them again only after Keycloak did.
        try
        {
            if (locked)
            {
                await SetLocalAsync(local, locked: true, cancellationToken).ConfigureAwait(false);
                await identity.SetEnabledAsync(externalId, enabled: false, cancellationToken).ConfigureAwait(false);
                await identity.SignOutEverywhereAsync(externalId, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await identity.SetEnabledAsync(externalId, enabled: true, cancellationToken).ConfigureAwait(false);
                await SetLocalAsync(local, locked: false, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (IdentityAccountNotFoundException)
        {
            return UserAdminStatus.NotFound;
        }

        return UserAdminStatus.Ok;
    }

    private async Task SetLocalAsync(User? local, bool locked, CancellationToken cancellationToken)
    {
        if (local is null)
        {
            return;
        }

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

        // FR-03. Permission checks read the role from the token, so it applies at the user's next token refresh or sign-in.
        try
        {
            await identity.SetAdminAsync(externalId, isAdmin, cancellationToken).ConfigureAwait(false);
        }
        catch (IdentityAccountNotFoundException)
        {
            return UserAdminStatus.NotFound;
        }

        return UserAdminStatus.Ok;
    }
}
