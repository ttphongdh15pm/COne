using COne.Application.Authorization;

namespace COne.Api.Authorization;

/// <summary>For endpoints outside a community (e.g. creating one): resolves the current user or answers 403.</summary>
public sealed class CurrentUserFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var http = context.HttpContext;
        var user = await http.RequestServices.GetRequiredService<CurrentUserResolver>()
            .ResolveAsync(http.User, http.RequestAborted)
            .ConfigureAwait(false);
        if (user is null)
        {
            return Results.Problem(title: "Your account may not use this application.", statusCode: StatusCodes.Status403Forbidden);
        }

        http.Items[typeof(CurrentUser)] = user;
        return await next(context).ConfigureAwait(false);
    }
}

public static class CurrentUserEndpointExtensions
{
    public static TBuilder RequireCurrentUser<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(new CurrentUserFilter());
}
