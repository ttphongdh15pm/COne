using COne.Api.Authorization;
using COne.Application.Content;
using COne.Contracts.Content;

namespace COne.Api.Endpoints;

/// <summary>Rich text helpers for the editors (CT-040, ADR-0006).</summary>
public static class ContentEndpoints
{
    /// <summary>Pasting a whole document is fine; anything larger is not an announcement.</summary>
    public const int MaxHtmlLength = 1_000_000;

    /// <summary>Rate limit policy name: 30 preview requests per user per minute.</summary>
    public const string LinkPreviewRateLimit = "link-previews";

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

        // CT-042: titles of linked pages under comments. Limited per user, because each one makes the server open a page.
        group.MapPost("/link-previews", async (LinkPreviewRequest request, ILinkPreviewer previewer, CancellationToken ct) =>
            {
                if (request.Urls is not { Count: > 0 and <= LinkPreviewRequest.MaxUrls } urls)
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["urls"] = [$"Send 1 to {LinkPreviewRequest.MaxUrls} links."] });
                }

                var previews = new List<LinkPreviewResponse>();
                foreach (var text in urls.Distinct(StringComparer.Ordinal))
                {
                    if (Uri.TryCreate(text, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps))
                    {
                        previews.Add(new LinkPreviewResponse(text, url.Host, await previewer.GetTitleAsync(url, ct)));
                    }
                }

                return Results.Ok(previews);
            })
            .RequireRateLimiting(LinkPreviewRateLimit)
            .WithName("GetLinkPreviews");

        return app;
    }
}
