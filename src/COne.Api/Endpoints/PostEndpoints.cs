using COne.Api.Authorization;
using COne.Api.Storage;
using COne.Application.Files;
using COne.Application.Posts;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using COne.Domain.Communities;

namespace COne.Api.Endpoints;

/// <summary>
/// Announcements (FR-20, CT-030). Routes need ReadPosts (creating needs CreatePost in the channel); PostService decides
/// whether this user may change this post.
/// </summary>
public static class PostEndpoints
{
    private const int DefaultPageSize = 20;

    public static IEndpointRouteBuilder MapPostEndpoints(this IEndpointRouteBuilder app)
    {
        var channel = app.MapGroup("/api/communities/{communityId:guid}/channels/{channelId:guid}/posts").WithTags("Posts").RequireAuthorization();
        channel.MapPost("/", CreateAsync).RequireCommunityPermission(CommunityPermission.CreatePost).WithName("CreatePost");
        channel.MapGet("/", (Guid communityId, Guid channelId, int? page, int? pageSize, PostService posts, PostFiles files, HttpContext http, CancellationToken ct) =>
                ListAsync(communityId, channelId, page, pageSize, posts, files, http, ct))
            .RequireCommunityPermission(CommunityPermission.ReadPosts)
            .WithName("ListChannelPosts");

        var community = app.MapGroup("/api/communities/{communityId:guid}/posts").WithTags("Posts").RequireAuthorization();
        community.MapGet("/", (Guid communityId, int? page, int? pageSize, PostService posts, PostFiles files, HttpContext http, CancellationToken ct) =>
                ListAsync(communityId, null, page, pageSize, posts, files, http, ct))
            .RequireCommunityPermission(CommunityPermission.ReadPosts)
            .WithName("ListCommunityPosts");
        community.MapGet("/archive", (Guid communityId, int? page, int? pageSize, PostService posts, PostFiles files, HttpContext http, CancellationToken ct) =>
                ListAsync(communityId, null, page, pageSize, posts, files, http, ct, archive: true))
            .RequireCommunityPermission(CommunityPermission.ReadPosts)
            .WithName("ListArchivedPosts");
        community.MapPost("/{postId:guid}/schedule", ScheduleAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("SchedulePost");
        community.MapPost("/{postId:guid}/unschedule", UnscheduleAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("UnschedulePost");
        community.MapPut("/{postId:guid}/expiry", SetExpiryAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("SetPostExpiry");
        community.MapPost("/{postId:guid}/pin", (Guid communityId, Guid postId, PostService posts, PostFiles files, HttpContext http, CancellationToken ct) =>
                SetPinnedAsync(communityId, postId, true, posts, files, http, ct))
            .RequireCommunityPermission(CommunityPermission.PinPost)
            .WithName("PinPost");
        community.MapPost("/{postId:guid}/unpin", (Guid communityId, Guid postId, PostService posts, PostFiles files, HttpContext http, CancellationToken ct) =>
                SetPinnedAsync(communityId, postId, false, posts, files, http, ct))
            .RequireCommunityPermission(CommunityPermission.PinPost)
            .WithName("UnpinPost");
        community.MapGet("/drafts", ListDraftsAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("ListMyDrafts");
        community.MapGet("/{postId:guid}", GetAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("GetPost");
        community.MapPut("/{postId:guid}", UpdateAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("UpdatePost");
        community.MapPost("/{postId:guid}/publish", PublishAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("PublishPost");
        community.MapDelete("/{postId:guid}", DeleteAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("DeletePost");

        var attachments = community.MapGroup("/{postId:guid}/attachments");
        attachments.MapUploadRoutes(PostFiles.Attachments, CommunityPermission.ReadPosts, AttachmentUploadedAsync);
        attachments.MapDelete("/{attachmentId:guid}", RemoveAttachmentAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("RemoveAttachment");

        var cover = community.MapGroup("/{postId:guid}/cover");
        cover.MapUploadRoutes(PostFiles.Covers, CommunityPermission.ReadPosts, CoverUploadedAsync);
        cover.MapDelete("/", (Guid communityId, Guid postId, PostService posts, PostFiles files, HttpContext http, CancellationToken ct) =>
                SetCoverAsync(communityId, postId, null, posts, files, http, ct))
            .RequireCommunityPermission(CommunityPermission.ReadPosts)
            .WithName("RemovePostCover");

        return app;
    }

    private static async Task<IResult> CreateAsync(
        Guid communityId, Guid channelId, CreatePostRequest request, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var user = http.GetCurrentUser();
        var outcome = await posts.CreateDraftAsync(user, communityId, channelId, request.Title, request.BodyHtml, ct);
        if (outcome is not { Status: PostStatusCode.Ok, Post: { } post })
        {
            return ToProblem(outcome.Status);
        }

        var row = await posts.GetAsync(user, communityId, post.Id, ct);
        return row is null ? Results.NotFound() : Results.Created($"/api/communities/{communityId}/posts/{post.Id}", files.ToResponse(row, user.UserId, false));
    }

    private static async Task<IResult> ListAsync(
        Guid communityId, Guid? channelId, int? page, int? pageSize, PostService posts, PostFiles files, HttpContext http, CancellationToken ct,
        bool archive = false)
    {
        var user = http.GetCurrentUser();
        var current = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, PostService.MaxPageSize);
        var result = await posts.ListAsync(communityId, channelId, current, size, ct, archive);
        var canEditAny = await posts.CanEditAnyAsync(user, communityId, ct);
        return Results.Ok(new PagedResponse<PostResponse>([.. result.Items.Select(r => files.ToResponse(r, user.UserId, canEditAny))], result.Total, current, size));
    }

    private static async Task<IResult> ListDraftsAsync(Guid communityId, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var user = http.GetCurrentUser();
        var drafts = await posts.ListDraftsAsync(user, communityId, ct);
        return Results.Ok(drafts.Select(r => files.ToResponse(r, user.UserId, false)).ToList());
    }

    private static async Task<IResult> GetAsync(Guid communityId, Guid postId, PostService posts, PostFiles files, HttpContext http, CancellationToken ct) =>
        await RespondWithPostAsync(communityId, postId, posts, files, http, ct);

    private static async Task<IResult> UpdateAsync(
        Guid communityId, Guid postId, UpdatePostRequest request, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var outcome = await posts.UpdateAsync(http.GetCurrentUser(), communityId, postId, request.Title, request.BodyHtml, ct);
        return outcome.Status == PostStatusCode.Ok ? await RespondWithPostAsync(communityId, postId, posts, files, http, ct) : ToProblem(outcome.Status);
    }

    private static async Task<IResult> PublishAsync(Guid communityId, Guid postId, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var outcome = await posts.PublishAsync(http.GetCurrentUser(), communityId, postId, ct);
        return outcome.Status == PostStatusCode.Ok ? await RespondWithPostAsync(communityId, postId, posts, files, http, ct) : ToProblem(outcome.Status);
    }

    private static async Task<IResult> ScheduleAsync(
        Guid communityId, Guid postId, SchedulePostRequest request, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var outcome = await posts.ScheduleAsync(http.GetCurrentUser(), communityId, postId, request.PublishAt, ct);
        return outcome.Status == PostStatusCode.Ok
            ? await RespondWithPostAsync(communityId, postId, posts, files, http, ct)
            : outcome.Status == PostStatusCode.Invalid
                ? Results.Problem(title: "Choose a time in the future, before the post's end date.", statusCode: StatusCodes.Status400BadRequest)
                : ToProblem(outcome.Status);
    }

    private static async Task<IResult> UnscheduleAsync(Guid communityId, Guid postId, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var outcome = await posts.UnscheduleAsync(http.GetCurrentUser(), communityId, postId, ct);
        return outcome.Status == PostStatusCode.Ok ? await RespondWithPostAsync(communityId, postId, posts, files, http, ct) : ToProblem(outcome.Status);
    }

    private static async Task<IResult> SetExpiryAsync(
        Guid communityId, Guid postId, SetPostExpiryRequest request, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var outcome = await posts.SetExpiryAsync(http.GetCurrentUser(), communityId, postId, request.ExpiresAt, ct);
        return outcome.Status == PostStatusCode.Ok
            ? await RespondWithPostAsync(communityId, postId, posts, files, http, ct)
            : outcome.Status == PostStatusCode.Invalid
                ? Results.Problem(title: "The end date must be in the future and after the publishing time.", statusCode: StatusCodes.Status400BadRequest)
                : ToProblem(outcome.Status);
    }

    private static async Task<IResult> SetPinnedAsync(
        Guid communityId, Guid postId, bool pinned, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var outcome = await posts.SetPinnedAsync(communityId, postId, pinned, ct);
        return outcome.Status switch
        {
            PostStatusCode.Ok => await RespondWithPostAsync(communityId, postId, posts, files, http, ct),
            PostStatusCode.Conflict => Results.Problem(
                title: "A channel has at most 3 pinned posts. Unpin one first.", statusCode: StatusCodes.Status409Conflict, type: "https://cone/errors/pin-limit"),
            _ => ToProblem(outcome.Status),
        };
    }

    private static async Task<IResult> DeleteAsync(Guid communityId, Guid postId, PostService posts, HttpContext http, CancellationToken ct)
    {
        var outcome = await posts.DeleteAsync(http.GetCurrentUser(), communityId, postId, ct);
        return outcome.Status == PostStatusCode.Ok ? Results.NoContent() : ToProblem(outcome.Status);
    }

    private static async Task<IResult> AttachmentUploadedAsync(Guid communityId, StoredObject stored, string? fileName, HttpContext http, CancellationToken ct)
    {
        var services = http.RequestServices;
        var posts = services.GetRequiredService<PostService>();
        var files = services.GetRequiredService<PostFiles>();
        var postId = RoutePostId(http);
        var name = string.IsNullOrWhiteSpace(fileName) ? stored.Key[(stored.Key.LastIndexOf('/') + 1)..] : fileName;
        var outcome = await posts.AddAttachmentAsync(http.GetCurrentUser(), communityId, postId, name, stored.ContentType, stored.SizeBytes, stored.Key, ct);
        if (outcome.Status != PostStatusCode.Ok)
        {
            await files.TryDeleteAsync(stored.Key, ct);
            return ToProblem(outcome.Status);
        }

        return await RespondWithPostAsync(communityId, postId, posts, files, http, ct);
    }

    private static async Task<IResult> RemoveAttachmentAsync(
        Guid communityId, Guid postId, Guid attachmentId, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var outcome = await posts.RemoveAttachmentAsync(http.GetCurrentUser(), communityId, postId, attachmentId, ct);
        if (outcome.Status != PostStatusCode.Ok)
        {
            return ToProblem(outcome.Status);
        }

        if (outcome.RemovedKey is { } key)
        {
            await files.TryDeleteAsync(key, ct);
        }

        return await RespondWithPostAsync(communityId, postId, posts, files, http, ct);
    }

    private static Task<IResult> CoverUploadedAsync(Guid communityId, StoredObject stored, string? fileName, HttpContext http, CancellationToken ct)
    {
        var services = http.RequestServices;
        return SetCoverAsync(communityId, RoutePostId(http), stored.Key, services.GetRequiredService<PostService>(), services.GetRequiredService<PostFiles>(), http, ct);
    }

    private static async Task<IResult> SetCoverAsync(
        Guid communityId, Guid postId, string? key, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var outcome = await posts.SetCoverImageAsync(http.GetCurrentUser(), communityId, postId, key, ct);
        if (outcome.Status != PostStatusCode.Ok)
        {
            if (key is not null)
            {
                await files.TryDeleteAsync(key, ct);
            }

            return ToProblem(outcome.Status);
        }

        if (outcome.RemovedKey is { } previous)
        {
            await files.TryDeleteAsync(previous, ct);
        }

        return await RespondWithPostAsync(communityId, postId, posts, files, http, ct);
    }

    private static async Task<IResult> RespondWithPostAsync(Guid communityId, Guid postId, PostService posts, PostFiles files, HttpContext http, CancellationToken ct)
    {
        var user = http.GetCurrentUser();
        var row = await posts.GetAsync(user, communityId, postId, ct);
        return row is null
            ? Results.NotFound()
            : Results.Ok(files.ToResponse(row, user.UserId, row.Post.IsPublished && await posts.CanEditAnyAsync(user, communityId, ct)));
    }

    private static Guid RoutePostId(HttpContext http) =>
        Guid.TryParse(http.Request.RouteValues["postId"]?.ToString(), out var id) ? id : Guid.Empty;

    private static IResult ToProblem(PostStatusCode status) => status switch
    {
        PostStatusCode.NotFound => Results.NotFound(),
        PostStatusCode.Forbidden => Results.Problem(title: "You may not change this post.", statusCode: StatusCodes.Status403Forbidden),
        PostStatusCode.Conflict => Results.Problem(
            title: "Not possible now: the channel is archived, the post is already published, or it has 10 attachments.",
            statusCode: StatusCodes.Status409Conflict),
        _ => Results.Problem(title: "A title of at most 200 characters is required.", statusCode: StatusCodes.Status400BadRequest),
    };
}
