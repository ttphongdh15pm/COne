using COne.Application.Authorization;
using COne.Domain.Communities;

namespace COne.Api.Authorization;

/// <summary>
/// Shared permission check for every community endpoint (CT-011). Reads {communityId} and optional {channelId}
/// from the route, answers 404 when the community is hidden or missing and 403 when the action is not allowed.
/// On success the resolved <see cref="CurrentUser"/> is available through <see cref="CurrentUserExtensions.GetCurrentUser"/>.
/// </summary>
public sealed class CommunityPermissionFilter(CommunityPermission permission) : IEndpointFilter
{
    public const string CommunityIdRouteKey = "communityId";
    public const string ChannelIdRouteKey = "channelId";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var http = context.HttpContext;
        if (!TryGetRouteGuid(http, CommunityIdRouteKey, out var communityId))
        {
            return Results.NotFound();
        }

        Guid? channelId = TryGetRouteGuid(http, ChannelIdRouteKey, out var channel) ? channel : null;

        var user = await http.RequestServices.GetRequiredService<CurrentUserResolver>()
            .ResolveAsync(http.User, http.RequestAborted)
            .ConfigureAwait(false);
        if (user is null)
        {
            return Results.Problem(title: "Your account may not use this application.", statusCode: StatusCodes.Status403Forbidden);
        }

        var outcome = await http.RequestServices.GetRequiredService<CommunityAuthorizer>()
            .AuthorizeAsync(user, communityId, permission, channelId, http.RequestAborted)
            .ConfigureAwait(false);

        switch (outcome)
        {
            case AuthorizationOutcome.Allowed:
                http.Items[typeof(CurrentUser)] = user;
                return await next(context).ConfigureAwait(false);
            case AuthorizationOutcome.NotFound:
                return Results.NotFound();
            default:
                return Results.Problem(title: "You are not allowed to do this in this community.", statusCode: StatusCodes.Status403Forbidden);
        }
    }

    private static bool TryGetRouteGuid(HttpContext http, string key, out Guid value)
    {
        value = Guid.Empty;
        return http.Request.RouteValues.TryGetValue(key, out var raw) && Guid.TryParse(raw?.ToString(), out value);
    }
}

public static class CommunityPermissionEndpointExtensions
{
    /// <summary>Usage: <c>group.MapPost("/{communityId:guid}/channels", ...).RequireCommunityPermission(CommunityPermission.ManageChannels)</c>.</summary>
    public static TBuilder RequireCommunityPermission<TBuilder>(this TBuilder builder, CommunityPermission permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(new CommunityPermissionFilter(permission));
}

public static class CurrentUserExtensions
{
    /// <summary>The user resolved by <see cref="CommunityPermissionFilter"/>; throws if the endpoint has no permission filter.</summary>
    public static CurrentUser GetCurrentUser(this HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        return http.Items[typeof(CurrentUser)] as CurrentUser
            ?? throw new InvalidOperationException("No current user: add RequireCommunityPermission to the endpoint.");
    }
}
