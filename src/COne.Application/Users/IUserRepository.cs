using COne.Domain.Users;

namespace COne.Application.Users;

/// <summary>Port for user persistence; implemented in Infrastructure.</summary>
public interface IUserRepository
{
    Task<User?> FindByExternalIdAsync(string externalId, CancellationToken cancellationToken);

    /// <summary>CT-013: the COne users of these Keycloak accounts; accounts that never signed in are missing.</summary>
    Task<IReadOnlyList<User>> ListByExternalIdsAsync(IReadOnlyCollection<string> externalIds, CancellationToken cancellationToken);

    /// <summary>Tracked.</summary>
    Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken);

    void Add(User user);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
