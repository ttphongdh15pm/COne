using COne.Api.Authorization;
using COne.Application.Posts;
using COne.Contracts.Posts;
using COne.Domain.Communities;
using COne.Domain.Posts;

namespace COne.Api.Endpoints;

/// <summary>Comments with one level of replies and @mentions (CT-070, FR-50).</summary>
public static class CommentEndpoints
{
    public static IEndpointRouteBuilder MapCommentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/communities/{communityId:guid}/posts/{postId:guid}/comments").WithTags("Comments").RequireAuthorization();

        group.MapGet("/", ListAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("ListComments");
        group.MapPost("/", CreateAsync).RequireCommunityPermission(CommunityPermission.Comment).WithName("CreateComment");
        group.MapPut("/{commentId:guid}", UpdateAsync).RequireCommunityPermission(CommunityPermission.Comment).WithName("UpdateComment");

        // The author (who had Comment) or a moderator (DeleteAnyComment); the service decides which applies.
        group.MapDelete("/{commentId:guid}", DeleteAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("DeleteComment");

        // The post's author or someone with EditAnyPost; the service decides.
        group.MapPut("/settings", SetEnabledAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("SetCommentsEnabled");
        return app;
    }

    private static async Task<IResult> ListAsync(Guid communityId, Guid postId, CommentService comments, HttpContext http, CancellationToken ct)
    {
        var user = http.GetCurrentUser();
        var (status, list) = await comments.ListAsync(user, communityId, postId, ct);
        return list is null ? ToProblem(status) : Results.Ok(await WithReactionsAsync(ToResponse(list, user.UserId), communityId, http, ct));
    }

    private static async Task<IResult> CreateAsync(
        Guid communityId, Guid postId, CreateCommentRequest request, CommentService comments, HttpContext http, CancellationToken ct)
    {
        var outcome = await comments.CreateAsync(http.GetCurrentUser(), communityId, postId, request.ParentId, request.BodyHtml, ct);
        return outcome.Status == PostStatusCode.Ok
            ? await RespondWithListAsync(communityId, postId, comments, http, StatusCodes.Status201Created, ct)
            : ToProblem(outcome.Status);
    }

    private static async Task<IResult> UpdateAsync(
        Guid communityId, Guid postId, Guid commentId, UpdateCommentRequest request, CommentService comments, HttpContext http, CancellationToken ct)
    {
        var outcome = await comments.UpdateAsync(http.GetCurrentUser(), communityId, postId, commentId, request.BodyHtml, ct);
        return outcome.Status == PostStatusCode.Ok
            ? await RespondWithListAsync(communityId, postId, comments, http, StatusCodes.Status200OK, ct)
            : ToProblem(outcome.Status);
    }

    private static async Task<IResult> DeleteAsync(Guid communityId, Guid postId, Guid commentId, CommentService comments, HttpContext http, CancellationToken ct)
    {
        var status = await comments.DeleteAsync(http.GetCurrentUser(), communityId, postId, commentId, ct);
        return status == PostStatusCode.Ok ? Results.NoContent() : ToProblem(status);
    }

    private static async Task<IResult> SetEnabledAsync(
        Guid communityId, Guid postId, SetCommentsEnabledRequest request, CommentService comments, HttpContext http, CancellationToken ct)
    {
        var (status, _) = await comments.SetEnabledAsync(http.GetCurrentUser(), communityId, postId, request.Enabled, ct);
        return status == PostStatusCode.Ok
            ? await RespondWithListAsync(communityId, postId, comments, http, StatusCodes.Status200OK, ct)
            : ToProblem(status);
    }

    private static async Task<IResult> RespondWithListAsync(
        Guid communityId, Guid postId, CommentService comments, HttpContext http, int statusCode, CancellationToken ct)
    {
        var user = http.GetCurrentUser();
        var (status, list) = await comments.ListAsync(user, communityId, postId, ct);
        return list is null ? ToProblem(status) : Results.Json(await WithReactionsAsync(ToResponse(list, user.UserId), communityId, http, ct), statusCode: statusCode);
    }

    /// <summary>CT-071: reactions on every comment and reply, and whether the user may react.</summary>
    private static async Task<CommentListResponse> WithReactionsAsync(CommentListResponse list, Guid communityId, HttpContext http, CancellationToken ct)
    {
        var user = http.GetCurrentUser();
        var reactions = http.RequestServices.GetRequiredService<ReactionService>();
        var ids = list.Comments.SelectMany(c => c.Replies.Select(r => r.Id).Prepend(c.Id)).ToList();
        var summaries = await reactions.SummarizeAsync(user, ReactionTarget.Comment, ids, ct);

        // A placeholder (deleted, or hidden by a moderator: CT-100) shows no reactions, so not who reacted either.
        CommentResponse Attach(CommentResponse c) => c with
        {
            Reactions = PostEndpoints.ToReactions(c.IsDeleted ? null : summaries.GetValueOrDefault(c.Id)),
            Replies = [.. c.Replies.Select(Attach)],
        };
        return list with { Comments = [.. list.Comments.Select(Attach)], CanReact = await reactions.CanReactAsync(user, communityId, ct) };
    }

    private static CommentListResponse ToResponse(CommentList list, Guid userId)
    {
        CommentResponse Map(CommentRow row, IReadOnlyList<CommentResponse> replies)
        {
            var comment = row.Comment;
            var mine = comment.AuthorId == userId;

            // CT-100: a hidden comment looks deleted to everyone but its author and the moderators.
            var gone = comment.IsDeleted || list.IsConcealed(comment, userId);
            return new CommentResponse(
                comment.Id,
                comment.PostId,
                comment.ParentId,
                comment.AuthorId,
                row.Author.DisplayName,
                gone ? string.Empty : comment.BodyHtml,
                comment.CreatedAt,
                comment.EditedAt,
                gone,
                mine && !gone && list.CanComment,
                !gone && (mine || list.CanModerate),
                replies)
            {
                IsHidden = !gone && comment.IsHidden,
                CanReport = !gone && !mine,
                CanUnhide = !gone && !mine && comment.IsHidden && list.CanSeeHidden,
            };
        }

        var threads = list.Threads.Select(t => Map(t.Comment, [.. t.Replies.Select(r => Map(r, []))])).ToList();
        var count = list.Threads.Sum(t => (t.Comment.Comment.IsDeleted || list.IsConcealed(t.Comment.Comment, userId) ? 0 : 1) + t.Replies.Count);
        return new CommentListResponse(list.Post.Id, !list.Post.CommentsDisabled, list.CanComment, list.CanToggle, count, threads);
    }

    private static IResult ToProblem(PostStatusCode status) => status switch
    {
        PostStatusCode.NotFound => Results.NotFound(),
        PostStatusCode.Forbidden => Results.Problem(title: "You may not change this comment.", statusCode: StatusCodes.Status403Forbidden),
        PostStatusCode.Conflict => Results.Problem(title: "Comments are turned off for this post.", statusCode: StatusCodes.Status409Conflict),
        _ => Results.Problem(title: $"A comment needs text, at most {Comment.MaxBodyLength} characters.", statusCode: StatusCodes.Status400BadRequest),
    };
}
