using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using COne.Web.Api;
using COne.Web.Localization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace COne.Web.Authentication;

/// <summary>
/// Sign-in with Keycloak (OpenID Connect, code + PKCE) and a server-side session (BFF, ADR-0005, CT-017).
/// The browser only holds an HttpOnly cookie; access and refresh tokens live in <see cref="TokenStore"/>.
/// </summary>
public static class WebAuthentication
{
    public const string SectionName = "Authentication";
    public const string SessionClaim = "cone_session";
    public const string LoginPath = "/account/login";
    public const string LogoutPath = "/account/logout";
    public const string DeniedPath = "/account/denied";

    /// <summary>Set at sign-in when the user holds the Admin role (CT-013).</summary>
    public const string AdminClaim = "cone:admin";

    public static IServiceCollection AddConeWebAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var apiBaseAddress = new Uri((configuration["Api:BaseUrl"] ?? "http://localhost:5080").TrimEnd('/') + "/");

        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<TokenStore>();
        services.AddScoped<SignInCompletion>();
        services.AddScoped<IAccessTokenProvider, AccessTokenProvider>();
        services.AddHttpClient<ITokenRefresher, KeycloakTokenRefresher>();
        services.AddHttpClient(SignInCompletion.HttpClientName, client => client.BaseAddress = apiBaseAddress);
        services.AddHttpClient<IConeApiClient, ConeApiClient>(client => client.BaseAddress = apiBaseAddress);
        services.AddScoped<IFeedEvents, FeedEvents>();

        services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie(options =>
            {
                options.Cookie.Name = "cone.auth";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = true;
                options.Events.OnValidatePrincipal = ValidateSessionAsync;
            })
            .AddOpenIdConnect(options =>
            {
                if (section["Authority"] is { Length: > 0 } authority)
                {
                    options.Authority = authority;
                }

                // Inside the container network the metadata comes from http://auth:8080 (see deploy/compose.yaml).
                if (section["MetadataAddress"] is { Length: > 0 } metadata)
                {
                    options.MetadataAddress = metadata;
                }

                options.ClientId = section["ClientId"] ?? "cone-web";
                options.ClientSecret = section["ClientSecret"];
                options.ResponseType = OpenIdConnectResponseType.Code;
                options.UsePkce = true;
                options.Scope.Clear();
                options.Scope.Add("openid");
                options.Scope.Add("profile");
                options.Scope.Add("email");
                options.SaveTokens = false;
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "name";
                options.RequireHttpsMetadata = section.GetValue("RequireHttpsMetadata", true);
                options.Events.OnTokenValidated = CompleteSignInAsync;
                options.Events.OnRedirectToIdentityProviderForSignOut = EndSessionAsync;
            });

        // Every page requires a signed-in user unless it opts out with [AllowAnonymous].
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddCascadingAuthenticationState();

        return services;
    }

    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(LoginPath, (string? returnUrl) => Results.Challenge(
                new AuthenticationProperties { RedirectUri = CultureSelection.SafeLocalPath(returnUrl) },
                [OpenIdConnectDefaults.AuthenticationScheme]))
            .AllowAnonymous()
            .ExcludeFromDescription();

        // The antiforgery middleware only records the result for endpoints without form binding: reject here.
        app.MapPost(LogoutPath, (HttpContext context) =>
                context.Features.Get<IAntiforgeryValidationFeature>() is { IsValid: false }
                    ? Results.BadRequest()
                    : Results.SignOut(
                        new AuthenticationProperties { RedirectUri = "/" },
                        [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]))
            .WithMetadata(new RequireAntiforgeryTokenAttribute())
            .ExcludeFromDescription();

        return app;
    }

    private static async Task CompleteSignInAsync(TokenValidatedContext context)
    {
        var response = context.TokenEndpointResponse;
        if (response?.AccessToken is not { Length: > 0 } accessToken || context.Principal?.Identity is not ClaimsIdentity identity)
        {
            context.Fail("Keycloak did not return an access token.");
            return;
        }

        var services = context.HttpContext.RequestServices;
        var outcome = await services.GetRequiredService<SignInCompletion>()
            .CompleteAsync(accessToken, context.HttpContext.RequestAborted)
            .ConfigureAwait(false);

        if (outcome.Status != SignInStatus.Ok)
        {
            context.Response.Redirect($"{DeniedPath}?reason={outcome.Status}");
            context.HandleResponse();
            return;
        }

        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var lifetime = int.TryParse(response.ExpiresIn, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) ? seconds : 300;
        var sessionKey = RandomNumberGenerator.GetHexString(32);
        services.GetRequiredService<TokenStore>().Set(
            sessionKey,
            new UserTokens(accessToken, response.RefreshToken, response.IdToken, now.AddSeconds(lifetime)));
        identity.AddClaim(new Claim(SessionClaim, sessionKey));

        // CT-013: only shows the administration link; the Api checks the role on every call.
        if (outcome.IsSystemAdmin)
        {
            identity.AddClaim(new Claim(AdminClaim, "true"));
        }

        // First sign-in on this browser: use the language saved in the user's profile (users.locale).
        if (outcome.Locale is { Length: > 0 } locale && !context.Request.Cookies.ContainsKey(CookieRequestCultureProvider.DefaultCookieName))
        {
            CultureSelection.AppendCookie(context.Response, context.Request.IsHttps, locale);
        }
    }

    private static Task ValidateSessionAsync(CookieValidatePrincipalContext context)
    {
        // Tokens are lost when the web app restarts: ask the user to sign in again.
        var sessionKey = context.Principal?.FindFirstValue(SessionClaim);
        var store = context.HttpContext.RequestServices.GetRequiredService<TokenStore>();
        if (sessionKey is null || !store.TryGet(sessionKey, out _))
        {
            context.RejectPrincipal();
            return context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }

        return Task.CompletedTask;
    }

    private static Task EndSessionAsync(RedirectContext context)
    {
        // Keycloak needs the id_token to end its own session (single sign-out).
        var sessionKey = context.HttpContext.User.FindFirstValue(SessionClaim);
        var store = context.HttpContext.RequestServices.GetRequiredService<TokenStore>();
        if (sessionKey is not null && store.TryGet(sessionKey, out var tokens))
        {
            context.ProtocolMessage.IdTokenHint = tokens.IdToken;
            store.Remove(sessionKey);
        }

        return Task.CompletedTask;
    }
}
