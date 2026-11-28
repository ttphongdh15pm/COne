using COne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Testcontainers.PostgreSql;

namespace COne.Api.IntegrationTests;

/// <summary>Api on a real PostgreSQL (Testcontainers) with test-signed tokens instead of Keycloak.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("docker.io/library/postgres:17").Build();

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", _database.GetConnectionString());
        builder.UseSetting("Database:PasswordFile", string.Empty);

        builder.ConfigureTestServices(services =>
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                // A static configuration means no call to Keycloak's metadata endpoint.
                options.Configuration = new OpenIdConnectConfiguration { Issuer = TestTokens.Issuer };
                options.TokenValidationParameters.ValidIssuer = TestTokens.Issuer;
                options.TokenValidationParameters.ValidAudience = TestTokens.Audience;
                options.TokenValidationParameters.IssuerSigningKey = TestTokens.SigningKey;
            }));
    }
}
