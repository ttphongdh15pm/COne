using COne.Contracts.Meta;

namespace COne.Api.Endpoints;

/// <summary>
/// One static class per feature, mapping a route group. Follow this shape for new features:
/// Endpoints/&lt;Feature&gt;Endpoints.cs with a Map&lt;Feature&gt;Endpoints extension.
/// </summary>
public static class MetaEndpoints
{
    public static IEndpointRouteBuilder MapMetaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/meta").WithTags("Meta");

        group.MapGet("/version", () =>
            new VersionResponse(typeof(MetaEndpoints).Assembly.GetName().Version?.ToString() ?? "0.0.0"))
            .WithName("GetVersion")
            .AllowAnonymous();

        return app;
    }
}
