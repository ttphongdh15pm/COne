using COne.Domain.Users;

namespace COne.Application.Users;

/// <summary>Port for user persistence; implemented in Infrastructure.</summary>
public interface IUserRepository
{
    Task<User?> FindByExternalIdAsync(string externalId, CancellationToken cancellationToken);

    void Add(User user);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
