using COne.Api.Authorization;
using COne.Api.Storage;
using COne.Application.Authorization;
using COne.Application.Bookmarks;
using COne.Application.Posts;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using COne.Domain.Communities;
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

    private static readonly CommunityPermission[] RightsAsked =
        [CommunityPermission.EditAnyPost, CommunityPermission.ViewReadStatsAny, CommunityPermission.HandleReports, CommunityPermission.React];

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
        CommunityAuthorizer authorizer, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var user = http.GetCurrentUser();
        var current = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, PostService.MaxPageSize);
        var result = await posts.ListHomeAsync(user, current, size, important == true, ct);

        // What the user may do differs per community: one read for every community on the page, then the same checks as
        // the community feed (EditAnyPost, ViewReadStatsAny, HandleReports, React).
        var allowed = await authorizer.AllowedAsync(
            user, [.. result.Items.Select(r => r.Post.CommunityId).Distinct()], RightsAsked, ct);

        var ids = result.Items.Select(r => r.Post.Id).ToList();
        var confirmed = await reads.ListConfirmedAsync(user, ids, ct);
        var summaries = await reactions.SummarizeAsync(user, ReactionTarget.Post, ids, ct);
        var saved = await bookmarks.ListSavedPostsAsync(user, ids, ct);
        var items = result.Items.Select(row =>
        {
            var can = allowed[row.Post.CommunityId];
            return files.ToResponse(
                row,
                user.UserId,
                can.Contains(CommunityPermission.EditAnyPost),
                confirmed.Contains(row.Post.Id),
                can.Contains(CommunityPermission.ViewReadStatsAny),
                can.Contains(CommunityPermission.HandleReports)) with
            {
                CommunityName = row.CommunityName,
                Reactions = PostEndpoints.ToReactions(summaries.GetValueOrDefault(row.Post.Id)),
                CanReact = can.Contains(CommunityPermission.React),
                SavedByMe = saved.Contains(row.Post.Id),
            };
        }).ToList();
        return Results.Ok(new PagedResponse<PostResponse>(items, result.Total, current, size));
    }
}
