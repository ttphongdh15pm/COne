using COne.Application.Authorization;
using COne.Application.Bookmarks;
using COne.Application.Communities;
using COne.Application.Content;
using COne.Application.Files;
using COne.Application.Jobs;
using COne.Application.Moderation;
using COne.Application.Notifications;
using COne.Application.Posts;
using COne.Application.Users;
using COne.Infrastructure.Antivirus;
using COne.Infrastructure.Content;
using COne.Infrastructure.Email;
using COne.Infrastructure.Identity;
using COne.Infrastructure.Jobs;
using COne.Infrastructure.Notifications;
using COne.Infrastructure.Persistence;
using COne.Infrastructure.Persistence.Repositories;
using COne.Infrastructure.Storage;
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
        // Every saved notification goes through the push pipeline (CT-080).
        services.AddScoped<NotificationPushInterceptor>();
        services.AddDbContext<AppDbContext>((provider, options) => options
            .UseNpgsql(connectionString)
            .AddInterceptors(provider.GetRequiredService<NotificationPushInterceptor>()));
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<INotificationEmailRepository, NotificationEmailRepository>();
        services.AddScoped<INotificationOptOutRepository, NotificationOptOutRepository>();

        // Notification email through the internal SMTP server (CT-080); off when Email:Host is not set.
        var email = EmailOptions.From(configuration);
        services.AddSingleton(email);
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddScoped<INotificationEmailComposer, NotificationEmailComposer>();

        // Virus scanning of uploads with the ClamAV container (CT-104).
        services.AddSingleton(AntivirusOptions.From(configuration));
        services.AddSingleton<IVirusScanner, ClamAvScanner>();
        services.AddScoped<IFileScanRepository, FileScanRepository>();
        services.AddScoped<IModerationRepository, ModerationRepository>();
        services.AddScoped<IUserRepository, UserRepository>();

        // Keycloak administration for the user admin page (CT-013); unavailable (503) when not configured.
        if (IdentityAdminOptions.From(configuration) is { } identityAdmin)
        {
            services.AddSingleton(identityAdmin);
            services.AddSingleton<IIdentityAdmin>(provider => new KeycloakIdentityAdmin(
                identityAdmin,
                new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }, disposeHandler: true),
                provider.GetRequiredService<TimeProvider>()));
        }
        else
        {
            services.AddSingleton<IIdentityAdmin, UnavailableIdentityAdmin>();
        }

        services.AddScoped<ICommunityAccessReader, CommunityAccessReader>();
        services.AddScoped<ICommunityRepository, CommunityRepository>();
        services.AddScoped<IChannelRepository, ChannelRepository>();
        services.AddScoped<IMemberRepository, MemberRepository>();
        services.AddScoped<IPostRepository, PostRepository>();
        services.AddScoped<IPostReadRepository, PostReadRepository>();
        services.AddScoped<ICommentRepository, CommentRepository>();
        services.AddScoped<IReactionRepository, ReactionRepository>();
        services.AddScoped<IBookmarkRepository, BookmarkRepository>();
        services.AddScoped<IIdempotencyStore, IdempotencyStore>();
        services.AddSingleton<IRichText, HtmlRichText>();
        services.AddSingleton(LinkPreviewOptions.From(configuration));
        services.AddSingleton<ILinkPreviewer, LinkPreviewer>();

        // S3-compatible file storage (CT-005); unset in some tests and tools.
        if (StorageOptions.From(configuration) is { } storage)
        {
            services.AddSingleton(storage);
            services.AddSingleton<IFileStorage, S3FileStorage>();
        }
        else
        {
            services.AddSingleton<IFileStorage, UnavailableFileStorage>();
        }

        // Always inject TimeProvider instead of calling DateTime.Now / DateTimeOffset.UtcNow.
        services.AddSingleton(TimeProvider.System);

        return services;
    }

    /// <summary>
    /// Reads ConnectionStrings:Default and, when Database:PasswordFile points to a Docker/Podman secret,
    /// takes the password from that file so it never appears in environment variables.
    /// </summary>
    public static string BuildConnectionString(IConfiguration configuration)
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
