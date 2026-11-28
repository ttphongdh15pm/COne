using COne.Application.Authorization;
using COne.Application.Communities;
using COne.Application.Users;
using COne.Infrastructure.Persistence;
using COne.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace COne.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = BuildConnectionString(configuration);
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICommunityAccessReader, CommunityAccessReader>();
        services.AddScoped<ICommunityRepository, CommunityRepository>();
        services.AddScoped<IChannelRepository, ChannelRepository>();
        services.AddScoped<IMemberRepository, MemberRepository>();

        // Always inject TimeProvider instead of calling DateTime.Now / DateTimeOffset.UtcNow.
        services.AddSingleton(TimeProvider.System);

        return services;
    }

    /// <summary>
    /// Reads ConnectionStrings:Default and, when Database:PasswordFile points to a Docker/Podman secret,
    /// takes the password from that file so it never appears in environment variables.
    /// </summary>
    internal static string BuildConnectionString(IConfiguration configuration)
    {
        var raw = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing connection string 'ConnectionStrings:Default'.");

        var passwordFile = configuration["Database:PasswordFile"];
        if (string.IsNullOrWhiteSpace(passwordFile) || !File.Exists(passwordFile))
        {
            return raw;
        }

        var builder = new NpgsqlConnectionStringBuilder(raw)
        {
            Password = File.ReadAllText(passwordFile).Trim(),
        };
        return builder.ConnectionString;
    }
}
