using COne.Application.Authorization;
using COne.Application.Bookmarks;
using COne.Application.Communities;
using COne.Application.Files;
using COne.Application.Jobs;
using COne.Application.Moderation;
using COne.Application.Notifications;
using COne.Application.Posts;
using COne.Application.Users;
using Microsoft.Extensions.DependencyInjection;

namespace COne.Application;

public static class ApplicationServiceCollectionExtensions
{
    /// <summary>Registers use cases. Each feature adds its handlers here.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<UserProvisioning>();
        services.AddScoped<UserAdministration>();
        services.AddScoped<CommunityAuthorizer>();
        services.AddScoped<CommunityService>();
        services.AddScoped<ChannelService>();
        services.AddScoped<MemberService>();
        services.AddScoped<UploadService>();
        services.AddScoped<PostService>();
        services.AddScoped<PublishDuePostsJob>();
        services.AddScoped<ReadService>();
        services.AddScoped<CommentService>();
        services.AddScoped<ReactionService>();
        services.AddScoped<BookmarkService>();
        services.AddScoped<PostNotificationJob>();
        services.AddScoped<NotificationEmailJob>();
        services.AddScoped<EmailSubscriptionService>();
        services.AddScoped<FileScanJob>();
        services.AddScoped<FileScanService>();
        services.AddScoped<ModerationService>();

        // Hosts with realtime clients (the Api) register their own notifier after this.
        services.AddSingleton<IPostNotifier, NullPostNotifier>();
        services.AddSingleton<INotificationPush, NullNotificationPush>();
        services.AddSingleton<IPostNotificationScheduler, NullPostNotificationScheduler>();
        services.AddSingleton<INotificationEmailScheduler, NullNotificationEmailScheduler>();
        services.AddSingleton<IFileScanScheduler, NullFileScanScheduler>();
        services.AddScoped<CleanupJobKeysJob>();

        return services;
    }
}
