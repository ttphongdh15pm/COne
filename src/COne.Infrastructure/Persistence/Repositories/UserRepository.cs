using COne.Application.Users;
using COne.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace COne.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(AppDbContext context) : IUserRepository
{
    public Task<User?> FindByExternalIdAsync(string externalId, CancellationToken cancellationToken) =>
        context.Users.FirstOrDefaultAsync(u => u.ExternalId == externalId, cancellationToken);

    public void Add(User user) => context.Users.Add(user);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
