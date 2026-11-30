using COne.Api.Authorization;
using COne.Api.Storage;
using COne.Application.Bookmarks;
using COne.Application.Files;
using COne.Application.Posts;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using COne.Domain.Communities;
using COne.Domain.Posts;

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
        channel.MapGet("/", (Guid communityId, Guid channelId, int? page, int? pageSize, bool? important, PostService posts, PostFiles files, HttpContext http, CancellationToken ct) =>
                ListAsync(communityId, channelId, page, pageSize, posts, files, http, ct, importantOnly: important == true))
            .RequireCommunityPermission(CommunityPermission.ReadPosts)
            .WithName("ListChannelPosts");

        var community = app.MapGroup("/api/communities/{communityId:guid}/posts").WithTags("Posts").RequireAuthorization();
        community.MapGet("/", (Guid communityId, int? page, int? pageSize, bool? important, PostService posts, PostFiles files, HttpContext http, CancellationToken ct) =>
                ListAsync(communityId, null, page, pageSize, posts, files, http, ct, importantOnly: important == true))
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
        community.MapPost("/{postId:guid}/confirm", ConfirmAsync).RequireCommunityPermission(CommunityPermission.ConfirmRead).WithName("ConfirmPostRead");
        community.MapGet("/{postId:guid}/reads", ReadStatsAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("GetPostReadStats");
        community.MapGet("/{postId:guid}/reads.csv", ReadStatsCsvAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("ExportPostReadStats");
        community.MapPost("/{postId:guid}/remind", RemindAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("RemindPostReaders");
        community.MapGet("/important/unread", async (Guid communityId, ReadService reads, HttpContext http, CancellationToken ct) =>
                Results.Ok(new UnreadCountResponse(await reads.CountUnreadImportantAsync(http.GetCurrentUser(), communityId, ct))))
            .RequireCommunityPermission(CommunityPermission.ReadPosts)
            .WithName("CountUnreadImportantPosts");
        community.MapPost("/{postId:guid}/view", async (Guid communityId, Guid postId, ReadService reads, HttpContext http, CancellationToken ct) =>
                await reads.RecordViewAsync(http.GetCurrentUser(), communityId, postId, ct) == PostStatusCode.Ok ? Results.NoContent() : Results.NotFound())
            .RequireCommunityPermission(CommunityPermission.ReadPosts)
            .WithName("RecordPostView");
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
        if (!TryParseImportance(request.Importance, out var importance))
        {
            return InvalidImportance();
        }

        var outcome = await posts.CreateDraftAsync(
            user, communityId, channelId, request.Title, request.BodyHtml, ct, request.RequiresReadConfirmation, importance ?? Importance.Normal);
        if (outcome is not { Status: PostStatusCode.Ok, Post: { } post })
        {
            return ToProblem(outcome.Status);
        }

        var row = await posts.GetAsync(user, communityId, post.Id, ct);
        return row is null ? Results.NotFound() : Results.Created($"/api/communities/{communityId}/posts/{post.Id}", files.ToResponse(row, user.UserId, false));
    }

    private static async Task<IResult> ListAsync(
        Guid communityId, Guid? channelId, int? page, int? pageSize, PostService posts, PostFiles files, HttpContext http, CancellationToken ct,
        bool archive = false, bool importantOnly = false)
    {
        var user = http.GetCurrentUser();
        var current = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, PostService.MaxPageSize);
        var result = await posts.ListAsync(user, communityId, channelId, current, size, ct, archive, importantOnly);
        var canEditAny = await posts.CanEditAnyAsync(user, communityId, ct);

        // A post counts as seen once it is opened (POST .../view), not when the feed lists it (CT-034).
        var reads = http.RequestServices.GetRequiredService<ReadService>();
        var confirmed = await reads.ListConfirmedAsync(user, [.. result.Items.Select(r => r.Post.Id)], ct);
        var canViewAnyStats = await reads.CanViewAnyStatsAsync(user, communityId, ct);
        var canModerate = await posts.CanSeeHiddenAsync(user, communityId, ct);
        var items = await WithReactionsAsync(
            [.. result.Items.Select(r => files.ToResponse(r, user.UserId, canEditAny, confirmed.Contains(r.Post.Id), canViewAnyStats, canModerate))],
            communityId,
            http,
            ct);
        return Results.Ok(new PagedResponse<PostResponse>(items, result.Total, current, size));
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
        if (!TryParseImportance(request.Importance, out var importance))
        {
            return InvalidImportance();
        }

        var outcome = await posts.UpdateAsync(
            http.GetCurrentUser(), communityId, postId, request.Title, request.BodyHtml, ct, request.RequiresReadConfirmation, importance);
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

    private static async Task<IResult> ConfirmAsync(Guid communityId, Guid postId, PostService posts, PostFiles files, ReadService reads, HttpContext http, CancellationToken ct)
    {
        var status = await reads.ConfirmAsync(http.GetCurrentUser(), communityId, postId, ct);
        return status switch
        {
            PostStatusCode.Ok => await RespondWithPostAsync(communityId, postId, posts, files, http, ct),
            PostStatusCode.Conflict => Results.Problem(title: "This post does not ask for a read confirmation.", statusCode: StatusCodes.Status409Conflict),
            _ => ToProblem(status),
        };
    }

    private static async Task<IResult> ReadStatsAsync(Guid communityId, Guid postId, ReadService reads, HttpContext http, CancellationToken ct)
    {
        var outcome = await reads.GetStatsAsync(http.GetCurrentUser(), communityId, postId, ct);
        if (outcome is not { Status: PostStatusCode.Ok, Stats: { } stats })
        {
            return ToProblem(outcome.Status);
        }

        var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        return Results.Ok(new ReadStatsResponse(
            stats.Post.Id,
            stats.Post.RequiresReadConfirmation,
            stats.Audience,
            stats.Viewed,
            stats.Confirmed,
            [.. stats.NotConfirmed.Select(ToReader)],
            stats.Post.ReadReminderSentAt,
            stats.Post.NextReminderAllowedAt(now)));
    }

    /// <summary>Everyone who should read the post, one row each (FR-23 "export to CSV"). UTF-8 with BOM so Excel shows Vietnamese names.</summary>
    private static async Task<IResult> ReadStatsCsvAsync(Guid communityId, Guid postId, ReadService reads, HttpContext http, CancellationToken ct)
    {
        var outcome = await reads.GetStatsAsync(http.GetCurrentUser(), communityId, postId, ct);
        if (outcome is not { Status: PostStatusCode.Ok, Stats: { } stats })
        {
            return ToProblem(outcome.Status);
        }

        var csv = ReadStatsCsv.Build(stats);
        return Results.File(csv, "text/csv; charset=utf-8", $"reads-{postId:N}.csv");
    }

    private static async Task<IResult> RemindAsync(Guid communityId, Guid postId, ReadService reads, HttpContext http, CancellationToken ct)
    {
        var outcome = await reads.RemindAsync(http.GetCurrentUser(), communityId, postId, ct);
        return outcome.Status switch
        {
            PostStatusCode.Ok => Results.Ok(new ReminderResponse(outcome.Reminded, outcome.NextAllowedAt)),
            PostStatusCode.Conflict when outcome.NextAllowedAt is null => Results.Problem(
                title: "The post is hidden by a moderator.", statusCode: StatusCodes.Status409Conflict),
            PostStatusCode.Conflict => Results.Problem(
                title: "A reminder was already sent in the last 24 hours.",
                statusCode: StatusCodes.Status409Conflict,
                type: "https://cone/errors/reminder-too-soon",
                extensions: new Dictionary<string, object?> { ["nextReminderAt"] = outcome.NextAllowedAt }),
            PostStatusCode.Invalid => Results.Problem(title: "This post does not ask for a read confirmation.", statusCode: StatusCodes.Status400BadRequest),
            _ => ToProblem(outcome.Status),
        };
    }

    /// <summary>Null (not sent) is valid and means "keep" or "normal"; anything outside <see cref="PostImportances"/> is not.</summary>
    private static bool TryParseImportance(string? value, out Importance? importance)
    {
        importance = value switch
        {
            PostImportances.Normal => Importance.Normal,
            PostImportances.Important => Importance.Important,
            PostImportances.Urgent => Importance.Urgent,
            _ => null,
        };
        return value is null || importance is not null;
    }

    private static IResult InvalidImportance() =>
        Results.ValidationProblem(new Dictionary<string, string[]> { ["importance"] = ["Use Normal, Important or Urgent."] });

    private static ReaderResponse ToReader(ReaderRow row) => new(row.User.Id, row.User.DisplayName, row.User.Email, row.ViewedAt, row.ConfirmedAt);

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
        if (row is null)
        {
            return Results.NotFound();
        }

        var reads = http.RequestServices.GetRequiredService<ReadService>();
        var confirmed = (await reads.ListConfirmedAsync(user, [row.Post.Id], ct)).Contains(row.Post.Id);
        var response = files.ToResponse(
            row,
            user.UserId,
            row.Post.IsPublished && await posts.CanEditAnyAsync(user, communityId, ct),
            confirmed,
            await reads.CanViewAnyStatsAsync(user, communityId, ct),
            await posts.CanSeeHiddenAsync(user, communityId, ct));
        return Results.Ok((await WithReactionsAsync([response], communityId, http, ct))[0]);
    }

    /// <summary>CT-071/CT-072: reactions of published posts, whether the user may react, and whether they saved it.</summary>
    private static async Task<IReadOnlyList<PostResponse>> WithReactionsAsync(
        IReadOnlyList<PostResponse> items, Guid communityId, HttpContext http, CancellationToken ct)
    {
        var user = http.GetCurrentUser();
        var reactions = http.RequestServices.GetRequiredService<ReactionService>();
        var published = items.Where(p => p.Status == PostStatuses.Published).Select(p => p.Id).ToList();
        if (published.Count == 0)
        {
            return items;
        }

        var summaries = await reactions.SummarizeAsync(user, ReactionTarget.Post, published, ct);
        var canReact = await reactions.CanReactAsync(user, communityId, ct);

        // CT-072: whether the user saved each post.
        var saved = await http.RequestServices.GetRequiredService<BookmarkService>().ListSavedPostsAsync(user, published, ct);
        return [.. items.Select(p => p.Status == PostStatuses.Published
            ? p with { Reactions = ToReactions(summaries.GetValueOrDefault(p.Id)), CanReact = canReact, SavedByMe = saved.Contains(p.Id) }
            : p)];
    }

    internal static IReadOnlyList<ReactionResponse> ToReactions(IReadOnlyList<ReactionSummary>? summaries) =>
        summaries is null ? [] : [.. summaries.Select(s => new ReactionResponse(s.Emoji, s.Count, s.Mine, s.People))];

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
