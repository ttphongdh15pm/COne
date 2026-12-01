using System.Collections.Concurrent;
using COne.Application.Users;

namespace COne.Api.IntegrationTests;

/// <summary>Keycloak's accounts in memory (CT-013): what the Api asked for is recorded in <see cref="Calls"/>.</summary>
public sealed class FakeIdentityAdmin : IIdentityAdmin
{
    public ConcurrentDictionary<string, IdentityAccount> Accounts { get; } = new(StringComparer.Ordinal);

    public ConcurrentQueue<string> Calls { get; } = new();

    /// <summary>Set to make every call fail as if Keycloak were down.</summary>
    public bool Down { get; set; }

    public IdentityAccount Add(string externalId, string email, string name, bool enabled = true, bool isAdmin = false) =>
        Accounts[externalId] = new IdentityAccount(externalId, email, email, name, enabled, isAdmin);

    public Task<IdentityAccountPage> ListAsync(string? search, bool? enabled, int skip, int take, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        var matching = Accounts.Values
            .Where(a => (search is null || a.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
                                        || a.Email.Contains(search, StringComparison.OrdinalIgnoreCase))
                        && (enabled is null || a.Enabled == enabled))
            .OrderBy(a => a.Email, StringComparer.Ordinal)
            .ToList();
        return Task.FromResult(new IdentityAccountPage([.. matching.Skip(skip).Take(take)], matching.Count));
    }

    public Task<IdentityAccount?> FindAsync(string externalId, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        return Task.FromResult(Accounts.GetValueOrDefault(externalId));
    }

    public Task SetEnabledAsync(string externalId, bool enabled, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        Calls.Enqueue($"{(enabled ? "enable" : "disable")}:{externalId}");
        Accounts[externalId] = Accounts[externalId] with { Enabled = enabled };
        return Task.CompletedTask;
    }

    public Task SignOutEverywhereAsync(string externalId, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        Calls.Enqueue($"logout:{externalId}");
        return Task.CompletedTask;
    }

    public Task SetAdminAsync(string externalId, bool isAdmin, CancellationToken cancellationToken)
    {
        ThrowIfDown();
        Calls.Enqueue($"{(isAdmin ? "grant" : "revoke")}:{externalId}");
        Accounts[externalId] = Accounts[externalId] with { IsAdmin = isAdmin };
        return Task.CompletedTask;
    }

    private void ThrowIfDown()
    {
        if (Down)
        {
            throw new IdentityAdminUnavailableException("Keycloak is down (test).");
        }
    }
}
