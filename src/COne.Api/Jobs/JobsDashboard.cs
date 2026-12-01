using System.Security.Claims;
using COne.Api.Authorization;
using COne.Application.Users;
using Hangfire;
using Hangfire.Dashboard;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace COne.Api.Jobs;

/// <summary>
/// Hangfire dashboard at /ops/jobs, for system admins only (CT-006). The rest of the Api uses bearer tokens; the
/// dashboard is opened in a browser, so it signs in with Keycloak (client cone-web) into its own cookie scoped to /ops.
/// </summary>
public static class JobsDashboard
{
    public const string Path = "/ops/jobs";
    public const string CookieScheme = "ops-cookie";
    public const string OidcScheme = "ops-oidc";
    public const string Policy = "jobs-dashboard";

    /// <summary>Claim set from the access token's realm roles at sign-in.</summary>
    public const string AdminClaim = "cone_admin";

    public static IServiceCollection AddJobsDashboard(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var auth = configuration.GetSection("Authentication");
        var ops = configuration.GetSection("Operations");

        services.AddAuthentication()
            .AddCookie(CookieScheme, options =>
            {
                options.Cookie.Name = "cone.ops";
                options.Cookie.Path = "/ops";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromHours(1);
                options.ForwardChallenge = OidcScheme;

                // CT-013: a locked admin, or one whose Admin role was removed, loses the dashboard on the next request,
                // not when this cookie expires. users.is_system_admin follows the role from the user's latest token.
                options.Events.OnValidatePrincipal = async context =>
                {
                    var subject = context.Principal?.FindFirstValue("sub");
                    var users = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                    var user = subject is null ? null : await users.FindByExternalIdAsync(subject, context.HttpContext.RequestAborted);
                    if (user is not { IsActive: true, IsSystemAdmin: true })
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieScheme);
                    }
                };
            })
            .AddOpenIdConnect(OidcScheme, options =>
            {
                options.SignInScheme = CookieScheme;
                options.CallbackPath = "/ops/signin-oidc";
                options.Authority = auth["Issuer"] is { Length: > 0 } issuer ? issuer : auth["Authority"];
                if (auth["MetadataAddress"] is { Length: > 0 } metadata)
                {
                    options.MetadataAddress = metadata;
                }

                options.RequireHttpsMetadata = auth.GetValue("RequireHttpsMetadata", true);
                options.ClientId = ops["ClientId"] ?? "cone-web";
                options.ClientSecret = ops["ClientSecret"];
                options.ResponseType = OpenIdConnectResponseType.Code;
                options.UsePkce = true;
                options.MapInboundClaims = false;
                options.SaveTokens = false;
                options.CorrelationCookie.Path = "/ops";
                options.NonceCookie.Path = "/ops";
                options.Events.OnTokenValidated = context =>
                {
                    if (context.Principal?.Identity is ClaimsIdentity identity && IsAdmin(context.TokenEndpointResponse?.AccessToken))
                    {
                        identity.AddClaim(new Claim(AdminClaim, "true"));
                    }

                    return Task.CompletedTask;
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policy, policy => policy
                .AddAuthenticationSchemes(CookieScheme)
                .RequireAuthenticatedUser()
                .RequireClaim(AdminClaim, "true"));

        return services;
    }

    public static IEndpointConventionBuilder MapJobsDashboard(this IEndpointRouteBuilder app) =>
        app.MapHangfireDashboard(Path, new DashboardOptions
        {
            // The endpoint policy does the check; Hangfire's own default would allow local requests only.
            Authorization = [new AdminDashboardFilter()],
            AppPath = "/",
            DisplayStorageConnectionString = false,
            DashboardTitle = "COne jobs",
        })
        .RequireAuthorization(Policy);

    /// <summary>
    /// The access token came straight from Keycloak's token endpoint over the back channel, so it is read, not
    /// validated again. Admin = realm role cone-admin (TS-6.1).
    /// </summary>
    public static bool IsAdmin(string? accessToken)
    {
        if (string.IsNullOrEmpty(accessToken))
        {
            return false;
        }

        var token = new JsonWebToken(accessToken);
        return CurrentUserResolver.IsSystemAdmin(new ClaimsPrincipal(new ClaimsIdentity(token.Claims)));
    }

    private sealed class AdminDashboardFilter : IDashboardAuthorizationFilter
    {
        public bool Authorize(DashboardContext context) => context.GetHttpContext().User.HasClaim(AdminClaim, "true");
    }
}
