using COne.Api.Authorization;
using COne.Api.Storage;
using COne.Application.Bookmarks;
using COne.Application.Posts;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using COne.Domain.Posts;

namespace COne.Api.Endpoints;

/// <summary>
/// The home feed (CT-035): announcements of every community the signed-in user is an active member of. The rows come
/// from the user's own memberships, so no community permission is checked per route; what the user may do with each
/// post is worked out per community, as in the community feed.
/// </summary>
public static class HomeEndpoints
{
    public const int DefaultPageSize = 20;

    public static IEndpointRouteBuilder MapHomeEndpoints(this IEndpointRouteBuilder app)
    {
        var home = app.MapGroup("/api/me/feed").WithTags("Home").RequireAuthorization().RequireCurrentUser();
        home.MapGet("/", ListAsync).WithName("ListHomeFeed");

        // FR-27: the badge of unread important and urgent posts over the whole home feed.
        home.MapGet("/important/unread", async (ReadService reads, HttpContext http, CancellationToken ct) =>
                Results.Ok(new UnreadCountResponse(await reads.CountUnreadImportantHomeAsync(http.GetCurrentUser(), ct))))
            .WithName("CountUnreadImportantHomePosts");
        return app;
    }

    private static async Task<IResult> ListAsync(
        int? page, int? pageSize, bool? important, PostService posts, ReadService reads, ReactionService reactions, BookmarkService bookmarks,
        PostFiles files, HttpContext http, CancellationToken ct)
    {
        var user = http.GetCurrentUser();
        var current = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, PostService.MaxPageSize);
        var result = await posts.ListHomeAsync(user, current, size, important == true, ct);

        // What the user may do differs per community; a page holds a few communities at most, so ask once for each.
        var rights = new Dictionary<Guid, Rights>();
        foreach (var communityId in result.Items.Select(r => r.Post.CommunityId).Distinct())
        {
            rights[communityId] = new Rights(
                await posts.CanEditAnyAsync(user, communityId, ct),
                await reads.CanViewAnyStatsAsync(user, communityId, ct),
                await posts.CanSeeHiddenAsync(user, communityId, ct),
                await reactions.CanReactAsync(user, communityId, ct));
        }

        var ids = result.Items.Select(r => r.Post.Id).ToList();
        var confirmed = await reads.ListConfirmedAsync(user, ids, ct);
        var summaries = await reactions.SummarizeAsync(user, ReactionTarget.Post, ids, ct);
        var saved = await bookmarks.ListSavedPostsAsync(user, ids, ct);
        var items = result.Items.Select(row =>
        {
            var can = rights[row.Post.CommunityId];
            return files.ToResponse(row, user.UserId, can.EditAny, confirmed.Contains(row.Post.Id), can.ViewAnyStats, can.Moderate) with
            {
                CommunityName = row.CommunityName,
                Reactions = PostEndpoints.ToReactions(summaries.GetValueOrDefault(row.Post.Id)),
                CanReact = can.React,
                SavedByMe = saved.Contains(row.Post.Id),
            };
        }).ToList();
        return Results.Ok(new PagedResponse<PostResponse>(items, result.Total, current, size));
    }

    private readonly record struct Rights(bool EditAny, bool ViewAnyStats, bool Moderate, bool React);
}
