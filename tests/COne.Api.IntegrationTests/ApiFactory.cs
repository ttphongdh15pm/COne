using COne.Application.Content;
using COne.Application.Files;
using COne.Application.Notifications;
using COne.Application.Users;
using COne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Testcontainers.PostgreSql;

namespace COne.Api.IntegrationTests;

/// <summary>Api on a real PostgreSQL (Testcontainers) with test-signed tokens instead of Keycloak.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string OpsAuthorizationEndpoint = "https://keycloak.test/auth/realms/cone/protocol/openid-connect/auth";

    // Shared by every test host (see ConfigureTestServices). Warnings and errors still reach the test output.
    private static readonly ILoggerFactory SharedLoggerFactory =
        LoggerFactory.Create(builder => builder.AddConsole().SetMinimumLevel(LogLevel.Warning));

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("docker.io/library/postgres:17").Build();
    private readonly SeaweedFsContainer _storage = new();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_database.StartAsync(), _storage.StartAsync());
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();

        // The S3 gateway may need a moment after its port answers.
        var files = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await files.EnsureBucketsAsync(CancellationToken.None);
                break;
            }
            catch (Exception) when (attempt < 30)
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
        }
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
        await _storage.DisposeAsync();
    }

    /// <summary>Link previews never reach the internet in tests; titles are set per URL.</summary>
    public FakeLinkPreviewer LinkPreviews { get; } = new();

    /// <summary>The Api has no Hangfire schema in tests: published posts are recorded here and tests run the job themselves.</summary>
    public RecordingPostNotificationScheduler Announcements { get; } = new();

    /// <summary>Email is on in tests, but nothing leaves the process: sent messages are recorded here.</summary>
    public RecordingEmailSender Emails { get; } = new();

    /// <summary>Urgent email that would be queued in Hangfire; tests run the job themselves.</summary>
    public RecordingEmailScheduler UrgentEmails { get; } = new();

    public string DatabaseConnectionString => _database.GetConnectionString();

    /// <summary>
    /// Virus scans in tests (CT-104): by default each finished upload is scanned at once by <see cref="Scanner"/>, so other
    /// tests see clean files as before. Turn <see cref="ScanControl.Inline"/> off to see the pending state.
    /// </summary>
    public ScanControl Scans { get; } = new();

    public FakeVirusScanner Scanner { get; } = new();

    /// <summary>Keycloak accounts for the user administration page (CT-013); no Keycloak in tests.</summary>
    public FakeIdentityAdmin Identities { get; } = new();

    /// <summary>Set by <see cref="BackplaneFixture"/>: the Valkey server the SignalR backplane uses (CT-080).</summary>
    public Func<string>? Backplane { get; init; }

    /// <summary>A second Api on the same database, storage and backplane, like a second replica in production.</summary>
    public WebApplicationFactory<Program> CreateReplica() => new ReplicaFactory(this);

    private sealed class ReplicaFactory(ApiFactory primary) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) => primary.ConfigureShared(builder);
    }

    public async Task<StoredObject?> FindStoredAsync(string key, StorageBucket bucket = StorageBucket.Uploads)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IFileStorage>().FindAsync(bucket, key, CancellationToken.None);
    }

    /// <summary>The storage key a community's cover was saved under (finished uploads move to a new key, CT-104).</summary>
    public async Task<string?> CoverKeyAsync(Guid communityId)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Communities
            .Where(c => c.Id == communityId).Select(c => c.CoverImageKey).FirstOrDefaultAsync();
    }

    public async Task<string> AttachmentKeyAsync(Guid attachmentId)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Attachments
            .Where(a => a.Id == attachmentId).Select(a => a.StorageKey).SingleAsync();
    }

    /// <summary>Runs the Worker's scan job for one file, as Hangfire would.</summary>
    public async Task ScanAsync(string key)
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<FileScanJob>().ScanAsync(key, CancellationToken.None);
    }

    public HttpClient CreateClientFor(string subject, string email, string name = "Test User", params string[] realmRoles)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", TestTokens.Create(subject, email, name, realmRoles));
        return client;
    }

    /// <summary>A new user with an allowed email, signed in.</summary>
    public HttpClient CreateNewUserClient(params string[] realmRoles)
    {
        var subject = $"sub-{Guid.NewGuid():N}";
        return CreateClientFor(subject, $"{subject}@tma.com.vn", "Test User", realmRoles);
    }

    /// <summary>In-app notifications of one type written for a user (the bell comes in CT-081).</summary>
    public async Task<int> CountNotificationsAsync(Guid userId, string type)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Notifications
            .CountAsync(n => n.UserId == userId && n.Type == type);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => ConfigureShared(builder);

    private void ConfigureShared(IWebHostBuilder builder)
    {
        if (Backplane is not null)
        {
            builder.UseSetting("Realtime:Redis", Backplane());
        }

        builder.UseSetting("ConnectionStrings:Default", _database.GetConnectionString());
        builder.UseSetting("Database:PasswordFile", string.Empty);
        builder.UseSetting("Storage:ServiceUrl", _storage.Url.ToString());
        builder.UseSetting("Storage:PublicUrl", _storage.Url.ToString());
        builder.UseSetting("Storage:AccessKey", SeaweedFsContainer.AccessKey);
        builder.UseSetting("Storage:SecretKey", SeaweedFsContainer.SecretKey);
        builder.UseSetting("Storage:EnsureBucketsOnStartup", "false");

        builder.ConfigureTestServices(services =>
        {
            // Hangfire keeps its log provider in a static (GlobalConfiguration), built from the first host's ILoggerFactory.
            // When that test host is disposed, jobs created by another host log through a disposed factory and throw
            // ObjectDisposedException. One shared factory that no host owns (DI does not dispose given instances) avoids it.
            services.AddSingleton<ILoggerFactory>(SharedLoggerFactory);
            services.AddSingleton<ILinkPreviewer>(LinkPreviews);
            services.AddSingleton<IPostNotificationScheduler>(Announcements);
            services.AddSingleton<IEmailSender>(Emails);
            services.AddSingleton<INotificationEmailScheduler>(UrgentEmails);
            services.AddSingleton<IVirusScanner>(Scanner);
            services.AddSingleton<IIdentityAdmin>(Identities);
            services.AddSingleton<IFileScanScheduler>(provider => new InlineFileScanScheduler(provider.GetRequiredService<IServiceScopeFactory>(), Scans));

            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                // A static configuration means no call to Keycloak's metadata endpoint.
                options.Configuration = new OpenIdConnectConfiguration { Issuer = TestTokens.Issuer };
                options.TokenValidationParameters.ValidIssuer = TestTokens.Issuer;
                options.TokenValidationParameters.ValidAudience = TestTokens.Audience;
                options.TokenValidationParameters.IssuerSigningKey = TestTokens.SigningKey;
            });

            // The jobs dashboard signs in through Keycloak; a static configuration avoids the network.
            var ops = new OpenIdConnectConfiguration
            {
                Issuer = TestTokens.Issuer,
                AuthorizationEndpoint = OpsAuthorizationEndpoint,
                TokenEndpoint = "https://keycloak.test/auth/realms/cone/protocol/openid-connect/token",
            };
            services.PostConfigure<OpenIdConnectOptions>(COne.Api.Jobs.JobsDashboard.OidcScheme, options =>
            {
                options.Configuration = ops;
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(ops);
            });
        });
    }
}

public sealed class FakeLinkPreviewer : ILinkPreviewer
{
    public System.Collections.Concurrent.ConcurrentDictionary<string, string> Titles { get; } = new();

    public Task<string?> GetTitleAsync(Uri url, CancellationToken cancellationToken) =>
        Task.FromResult(Titles.TryGetValue(url.AbsoluteUri, out var title) ? title : null);
}

public sealed class RecordingPostNotificationScheduler : IPostNotificationScheduler
{
    public System.Collections.Concurrent.ConcurrentQueue<Guid> Published { get; } = new();

    public void PostPublished(Guid postId) => Published.Enqueue(postId);
}

public sealed class RecordingEmailSender : IEmailSender
{
    public System.Collections.Concurrent.ConcurrentQueue<EmailMessage> Sent { get; } = new();

    public bool IsEnabled => true;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        Sent.Enqueue(message);
        return Task.CompletedTask;
    }
}

public sealed class RecordingEmailScheduler : INotificationEmailScheduler
{
    public System.Collections.Concurrent.ConcurrentQueue<Guid> Queued { get; } = new();

    public void SendNow(IReadOnlyList<Guid> notificationIds)
    {
        foreach (var id in notificationIds)
        {
            Queued.Enqueue(id);
        }
    }
}

public sealed class ScanControl
{
    public bool Inline { get; set; } = true;
}

/// <summary>Infected when the file contains the word EICAR; <see cref="Fail"/> makes clamd look unreachable.</summary>
public sealed class FakeVirusScanner : IVirusScanner
{
    public bool Fail { get; set; }

    public async Task<VirusScanResult> ScanAsync(Stream content, CancellationToken cancellationToken)
    {
        if (Fail)
        {
            throw new IOException("clamd is down");
        }

        using var reader = new StreamReader(content);
        var text = await reader.ReadToEndAsync(cancellationToken);
        return text.Contains("EICAR", StringComparison.Ordinal) ? new VirusScanResult(true, "Eicar-Test-Signature") : VirusScanResult.Clean;
    }
}

/// <summary>Runs the scan job inside the request instead of queueing it in Hangfire (there is no Hangfire schema in tests).</summary>
public sealed class InlineFileScanScheduler(IServiceScopeFactory scopes, ScanControl control) : IFileScanScheduler
{
    public void Scan(string storageKey)
    {
        if (!control.Inline)
        {
            return;
        }

        using var scope = scopes.CreateScope();
        scope.ServiceProvider.GetRequiredService<FileScanJob>().ScanAsync(storageKey, CancellationToken.None).GetAwaiter().GetResult();
    }
}
