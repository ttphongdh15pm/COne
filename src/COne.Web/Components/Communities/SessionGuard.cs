using COne.Web.Api;
using COne.Web.Authentication;
using Microsoft.AspNetCore.Components;

namespace COne.Web.Components.Communities;

/// <summary>Runs an Api call from a page; when the session is gone, sends the user to sign in again.</summary>
public static class SessionGuard
{
    public static async Task<T?> RunAsync<T>(NavigationManager navigation, Func<Task<T>> call)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(call);
        try
        {
            return await call();
        }
        catch (SessionExpiredException)
        {
            var returnUrl = "/" + navigation.ToBaseRelativePath(navigation.Uri);
            navigation.NavigateTo($"{WebAuthentication.LoginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}", forceLoad: true);
            return null;
        }
    }
}
