using COne.Localization;
using Microsoft.AspNetCore.Localization;

namespace COne.Web.Localization;

/// <summary>Request localization and the endpoint that switches language (NFR-07, TS-22).</summary>
public static class CultureSelection
{
    public const string SetPath = "/culture/set";

    public static RequestLocalizationOptions CreateOptions()
    {
        var cultures = Languages.Supported.ToList();
        var options = new RequestLocalizationOptions
        {
            DefaultRequestCulture = new RequestCulture(Languages.Default),
            SupportedCultures = cultures,
            SupportedUICultures = cultures,
            FallBackToParentCultures = true,
            FallBackToParentUICultures = true,
        };

        // Cookie first, then Accept-Language; drop the query-string provider.
        options.RequestCultureProviders =
        [
            new CookieRequestCultureProvider(),
            new AcceptLanguageHeaderRequestCultureProvider(),
        ];
        return options;
    }

    /// <summary>GET /culture/set?culture=en&amp;redirectUri=/calendar stores the choice in a cookie and goes back.</summary>
    public static IEndpointRouteBuilder MapCultureEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet(SetPath, (string? culture, string? redirectUri, HttpContext context) =>
            {
                AppendCookie(context.Response, context.Request.IsHttps, culture);
                return Results.LocalRedirect(SafeLocalPath(redirectUri));
            })
            .AllowAnonymous()
            .ExcludeFromDescription();

        return app;
    }

    /// <summary>Stores the language (resolved to a supported one) in the standard ASP.NET Core culture cookie.</summary>
    internal static void AppendCookie(HttpResponse response, bool secure, string? languageCode)
    {
        var selected = Languages.Resolve(languageCode);
        response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(selected)),
            new CookieOptions
            {
                MaxAge = TimeSpan.FromDays(365),
                IsEssential = true,
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = secure,
            });
    }

    /// <summary>Only same-site relative paths are allowed, to prevent open redirects.</summary>
    internal static string SafeLocalPath(string? redirectUri) =>
        !string.IsNullOrEmpty(redirectUri)
        && redirectUri.StartsWith('/')
        && !redirectUri.StartsWith("//", StringComparison.Ordinal)
        && !redirectUri.StartsWith("/\\", StringComparison.Ordinal)
            ? redirectUri
            : "/";
}
