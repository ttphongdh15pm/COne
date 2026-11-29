using COne.Api.Authorization;
using COne.Application.Posts;
using COne.Contracts.Posts;
using COne.Domain.Communities;

namespace COne.Api.Endpoints;

/// <summary>Emoji reactions on posts and comments (CT-071, FR-50, FR-52). Posting the same emoji again removes it.</summary>
public static class ReactionEndpoints
{
    public static IEndpointRouteBuilder MapReactionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/communities/{communityId:guid}/posts/{postId:guid}").WithTags("Reactions").RequireAuthorization();
        group.MapPost("/reactions", (Guid communityId, Guid postId, ToggleReactionRequest request, ReactionService reactions, HttpContext http, CancellationToken ct) =>
                ToggleAsync(communityId, postId, null, request, reactions, http, ct))
            .RequireCommunityPermission(CommunityPermission.React)
            .WithName("TogglePostReaction");
        group.MapPost("/comments/{commentId:guid}/reactions",
                (Guid communityId, Guid postId, Guid commentId, ToggleReactionRequest request, ReactionService reactions, HttpContext http, CancellationToken ct) =>
                    ToggleAsync(communityId, postId, commentId, request, reactions, http, ct))
            .RequireCommunityPermission(CommunityPermission.React)
            .WithName("ToggleCommentReaction");
        return app;
    }

    private static async Task<IResult> ToggleAsync(
        Guid communityId, Guid postId, Guid? commentId, ToggleReactionRequest request, ReactionService reactions, HttpContext http, CancellationToken ct)
    {
        var outcome = await reactions.ToggleAsync(http.GetCurrentUser(), communityId, postId, commentId, request.Emoji, ct);
        return outcome.Status switch
        {
            PostStatusCode.Ok => Results.Ok(PostEndpoints.ToReactions(outcome.Reactions)),
            PostStatusCode.NotFound => Results.NotFound(),
            PostStatusCode.Conflict => Results.Problem(
                title: $"At most {COne.Domain.Posts.Reaction.MaxPerUserAndTarget} different reactions per person.", statusCode: StatusCodes.Status409Conflict),
            _ => Results.ValidationProblem(new Dictionary<string, string[]> { ["emoji"] = ["Send a single emoji."] }),
        };
    }
}
