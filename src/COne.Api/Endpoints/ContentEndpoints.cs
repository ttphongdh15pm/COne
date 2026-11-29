using COne.Api.Authorization;
using COne.Application.Content;
using COne.Contracts.Content;

namespace COne.Api.Endpoints;

/// <summary>Rich text helpers for the editors (CT-040, ADR-0006).</summary>
public static class ContentEndpoints
{
    /// <summary>Pasting a whole document is fine; anything larger is not an announcement.</summary>
    public const int MaxHtmlLength = 1_000_000;

    public static IEndpointRouteBuilder MapContentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/content").WithTags("Content").RequireAuthorization().RequireCurrentUser();

        group.MapPost("/clean", (CleanHtmlRequest request, IRichText richText) =>
            {
                if (request.Html is not { Length: <= MaxHtmlLength } html)
                {
                    return Results.Problem(title: "The content is too long.", statusCode: StatusCodes.Status413PayloadTooLarge);
                }

                var profile = string.Equals(request.Profile, RichTextProfiles.Comment, StringComparison.OrdinalIgnoreCase)
                    ? RichTextProfile.Comment
                    : RichTextProfile.Full;
                return Results.Ok(new CleanHtmlResponse(richText.Sanitize(html, profile)));
            })
            .WithName("CleanHtml");

        return app;
    }
}
