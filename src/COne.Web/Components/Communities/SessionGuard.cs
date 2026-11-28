using System.Net;
using COne.Web.Api;
using COne.Web.Authentication;
using Microsoft.AspNetCore.Components;

namespace COne.Web.Components.Communities;

/// <summary>Runs an Api call from a page; when the session is gone, sends the user to sign in again.</summary>
public static class SessionGuard
{
    public static async Task<T?> RunAsync<T>(NavigationManager navigation, Func<Task<T>> call)
        where T : class?
    {
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(call);
        try
        {
            return await call();
        }
        catch (SessionExpiredException)
        {
            SignInAgain(navigation);
            return null;
        }
    }

    /// <summary>For calls that answer with a status only; null when the user is sent to sign in.</summary>
    public static async Task<HttpStatusCode?> RunAsync(NavigationManager navigation, Func<Task<HttpStatusCode>> call)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(call);
        try
        {
            return await call();
        }
        catch (SessionExpiredException)
        {
            SignInAgain(navigation);
            return null;
        }
    }

    private static void SignInAgain(NavigationManager navigation)
    {
        var returnUrl = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        navigation.NavigateTo($"{WebAuthentication.LoginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}", forceLoad: true);
    }
}
