using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace COne.Web.Tests.Support;

/// <summary>
/// Web app with a fake Keycloak (static OIDC metadata) and a test sign-in:
/// requests with the X-Test-User header are signed in as that user; others are anonymous.
/// </summary>
public sealed class WebFactory : WebApplicationFactory<Program>
{
    public const string AuthorizationEndpoint = "https://keycloak.test/auth/realms/cone/protocol/openid-connect/auth";
    public const string UserHeader = "X-Test-User";

    public HttpClient CreateAnonymousClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public HttpClient CreateSignedInClient(string name = "Test User")
    {
        var client = CreateAnonymousClient();
        client.DefaultRequestHeaders.Add(UserHeader, name);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            var configuration = new OpenIdConnectConfiguration
            {
                Issuer = "https://keycloak.test/auth/realms/cone",
                AuthorizationEndpoint = AuthorizationEndpoint,
                TokenEndpoint = "https://keycloak.test/auth/realms/cone/protocol/openid-connect/token",
                EndSessionEndpoint = "https://keycloak.test/auth/realms/cone/protocol/openid-connect/logout",
            };
            services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
            {
                options.Configuration = configuration;
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            });

            services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
            services.PostConfigure<AuthenticationOptions>(options => options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName);
        });
    }

    private sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "Test";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserHeader, out var name) || string.IsNullOrEmpty(name))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
                [new Claim("sub", "test-subject"), new Claim("name", name.ToString()), new Claim("email", "test@tma.com.vn")],
                SchemeName,
                "name",
                "role");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
        }
    }
}
