using COne.Domain.Users;

namespace COne.Application.Users;

public enum ProvisioningStatus
{
    Ready = 0,
    EmailDomainNotAllowed = 1,

    /// <summary>CT-013: an admin locked the account.</summary>
    Locked = 2,
}

public sealed record ProvisioningResult(ProvisioningStatus Status, User? User);

/// <summary>Finds the local user for a signed-in identity, creating it on first sign-in (FR-01).</summary>
public sealed class UserProvisioning(IUserRepository users, EmailDomainPolicy domainPolicy, TimeProvider timeProvider)
{
    public async Task<ProvisioningResult> EnsureUserAsync(ExternalIdentity identity, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(identity);

        // Checked on every call, so removing a domain from the configuration locks its users out.
        if (!domainPolicy.Allows(identity.Email))
        {
            return new ProvisioningResult(ProvisioningStatus.EmailDomainNotAllowed, null);
        }

        var user = await users.FindByExternalIdAsync(identity.Subject, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            var displayName = string.IsNullOrWhiteSpace(identity.DisplayName) ? identity.Email : identity.DisplayName;
            user = User.Create(identity.Subject, identity.Email, displayName, timeProvider.GetUtcNow());
            user.SetSystemAdmin(identity.IsSystemAdmin, timeProvider.GetUtcNow());
            users.Add(user);
            await users.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        else if (user.SetSystemAdmin(identity.IsSystemAdmin, timeProvider.GetUtcNow()))
        {
            // CT-104: background jobs read the admin role from here, so keep it in step with the token.
            await users.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        // CT-013: checked on every call, so a locked user is out at once, even with a token that is still valid.
        return user.IsActive
            ? new ProvisioningResult(ProvisioningStatus.Ready, user)
            : new ProvisioningResult(ProvisioningStatus.Locked, null);
    }
}
