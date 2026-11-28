using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace COne.Infrastructure.Persistence;

/// <summary>
/// Used only by `dotnet ef` (migrations). No database connection is opened when adding a migration.
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Port=5432;Database=cone;Username=cone")
            .Options;
        return new AppDbContext(options);
    }
}
