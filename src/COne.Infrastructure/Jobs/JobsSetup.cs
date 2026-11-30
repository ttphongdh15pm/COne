using COne.Application.Files;
using COne.Application.Jobs;
using COne.Application.Notifications;
using COne.Infrastructure.Antivirus;
using COne.Infrastructure.Notifications;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace COne.Infrastructure.Jobs;

/// <summary>
/// Hangfire on PostgreSQL (ADR-0004, CT-006, TS-10). The Api and the Worker share the storage; only the Worker runs
/// a server. Fetching uses row locks (SELECT ... FOR UPDATE SKIP LOCKED), so several workers never take the same job.
/// </summary>
public static class JobsSetup
{
    public const string SchemaName = "hangfire";

    // Hangfire's filters are process-wide; several hosts (e.g. parallel test servers) may configure them at once.
    private static readonly Lock FiltersLock = new();

    /// <summary>Scheduled jobs are checked this often, well inside the one-minute target.</summary>
    public static readonly TimeSpan SchedulePollingInterval = TimeSpan.FromSeconds(15);

    /// <summary>TS-10: three retries after 1, 5 and 15 minutes, then Failed.</summary>
    public static readonly int[] RetryDelaysInSeconds = [60, 300, 900];

    /// <param name="services">The services.</param>
    /// <param name="configuration">Reads the database connection.</param>
    /// <param name="prepareSchema">
    /// True in the Worker, which owns the hangfire schema and creates or upgrades it at start. The Api only enqueues jobs
    /// and shows the dashboard, so it neither connects nor changes the schema while starting.
    /// </param>
    public static IServiceCollection AddConeJobs(this IServiceCollection services, IConfiguration configuration, bool prepareSchema)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var connectionString = InfrastructureServiceCollectionExtensions.BuildConnectionString(configuration);

        services.AddHangfire((provider, config) => Configure(config, connectionString, provider.GetRequiredService<ILoggerFactory>(), prepareSchema));
        services.AddScoped<IBackgroundJobs, HangfireBackgroundJobs>();
        services.AddScoped<IPostNotificationScheduler, HangfirePostNotificationScheduler>();
        services.AddScoped<INotificationEmailScheduler, HangfireNotificationEmailScheduler>();
        services.AddScoped<IFileScanScheduler, HangfireFileScanScheduler>();
        return services;
    }

    /// <summary>Storage, serializer and the global filters. Public for tests that run their own servers.</summary>
    public static IGlobalConfiguration Configure(
        IGlobalConfiguration config, string connectionString, ILoggerFactory loggerFactory, bool prepareSchema = true)
    {
        ArgumentNullException.ThrowIfNull(config);
        config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                options => options.UseNpgsqlConnection(connectionString),
                new PostgreSqlStorageOptions
                {
                    SchemaName = SchemaName,
                    PrepareSchemaIfNecessary = prepareSchema,

                    // New jobs start within a couple of seconds instead of the default 15.
                    QueuePollInterval = TimeSpan.FromSeconds(2),
                });

        lock (FiltersLock)
        {
            ReplaceRetryFilter();
            foreach (var filter in GlobalJobFilters.Filters.Where(f => f.Instance is JobFailureAlertFilter).ToList())
            {
                GlobalJobFilters.Filters.Remove(filter.Instance);
            }

            config.UseFilter(new JobFailureAlertFilter(loggerFactory.CreateLogger<JobFailureAlertFilter>()));
        }

        return config;
    }

    /// <summary>Replaces Hangfire's default (10 attempts) with TS-10's policy for every job.</summary>
    public static void UseRetryPolicy()
    {
        lock (FiltersLock)
        {
            ReplaceRetryFilter();
        }
    }

    private static void ReplaceRetryFilter()
    {
        foreach (var filter in GlobalJobFilters.Filters.Where(f => f.Instance is AutomaticRetryAttribute).ToList())
        {
            GlobalJobFilters.Filters.Remove(filter.Instance);
        }

        GlobalJobFilters.Filters.Add(new AutomaticRetryAttribute
        {
            Attempts = RetryDelaysInSeconds.Length,
            DelaysInSeconds = RetryDelaysInSeconds,
            OnAttemptsExceeded = AttemptsExceededAction.Fail,
        });
    }

    /// <summary>Server options for the Worker; several instances may run side by side.</summary>
    public static BackgroundJobServerOptions ServerOptions(string serverName) => new()
    {
        ServerName = serverName,
        SchedulePollingInterval = SchedulePollingInterval,
        Queues = ["default"],
    };
}
