using COne.Api.Authorization;
using COne.Application.Bookmarks;
using COne.Application.Posts;
using COne.Contracts.Communities;
using COne.Contracts.Users;
using COne.Domain.Bookmarks;
using COne.Domain.Communities;

namespace COne.Api.Endpoints;

/// <summary>Personal bookmarks (CT-072, FR-55). Private: every call works on the signed-in user's own bookmarks.</summary>
public static class BookmarkEndpoints
{
    public const int DefaultPageSize = 20;

    public static IEndpointRouteBuilder MapBookmarkEndpoints(this IEndpointRouteBuilder app)
    {
        var post = app.MapGroup("/api/communities/{communityId:guid}/posts/{postId:guid}/bookmark").WithTags("Bookmarks").RequireAuthorization();
        post.MapPut("/", (Guid communityId, Guid postId, BookmarkService bookmarks, HttpContext http, CancellationToken ct) =>
                SetAsync(communityId, postId, true, bookmarks, http, ct))
            .RequireCommunityPermission(CommunityPermission.ReadPosts)
            .WithName("SavePost");
        post.MapDelete("/", (Guid communityId, Guid postId, BookmarkService bookmarks, HttpContext http, CancellationToken ct) =>
                SetAsync(communityId, postId, false, bookmarks, http, ct))
            .RequireCommunityPermission(CommunityPermission.ReadPosts)
            .WithName("UnsavePost");

        app.MapGet("/api/me/bookmarks", ListAsync).WithTags("Bookmarks").RequireAuthorization().RequireCurrentUser().WithName("ListMyBookmarks");
        return app;
    }

    private static async Task<IResult> SetAsync(Guid communityId, Guid postId, bool saved, BookmarkService bookmarks, HttpContext http, CancellationToken ct) =>
        await bookmarks.SetPostSavedAsync(http.GetCurrentUser(), communityId, postId, saved, ct) == PostStatusCode.Ok ? Results.NoContent() : Results.NotFound();

    /// <summary>No type means every type.</summary>
    private static bool TryParseType(string? value, out BookmarkTarget? target)
    {
        target = value switch
        {
            BookmarkTypes.Post => BookmarkTarget.Post,
            BookmarkTypes.Event => BookmarkTarget.Event,
            BookmarkTypes.Document => BookmarkTarget.Document,
            _ => null,
        };
        return string.IsNullOrEmpty(value) || target is not null;
    }

    private static async Task<IResult> ListAsync(
        string? type, string? search, int? page, int? pageSize, BookmarkService bookmarks, HttpContext http, CancellationToken ct)
    {
        if (!TryParseType(type, out var target))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["type"] = ["Use Post, Event or Document."] });
        }

        var current = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, BookmarkService.MaxPageSize);
        var result = await bookmarks.ListAsync(http.GetCurrentUser(), target, search, current, size, ct);
        return Results.Ok(new PagedResponse<SavedItemResponse>(
            [.. result.Items.Select(i => new SavedItemResponse(
                i.BookmarkId, i.Type.ToString(), i.TargetId, i.CommunityId, i.CommunityName, i.Title, i.Type == BookmarkTarget.Post ? i.Importance : null, i.SavedAt))],
            result.Total,
            current,
            size));
    }
}
