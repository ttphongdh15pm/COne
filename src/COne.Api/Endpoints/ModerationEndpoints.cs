using COne.Api.Authorization;
using COne.Application.Moderation;
using COne.Contracts.Moderation;
using COne.Domain.Communities;
using COne.Domain.Moderation;

namespace COne.Api.Endpoints;

/// <summary>Reports and the moderators' queue (FR-80, CT-100).</summary>
public static class ModerationEndpoints
{
    public static IEndpointRouteBuilder MapModerationEndpoints(this IEndpointRouteBuilder app)
    {
        var community = app.MapGroup("/api/communities/{communityId:guid}").WithTags("Moderation").RequireAuthorization();

        community.MapPost("/posts/{postId:guid}/reports", (Guid communityId, Guid postId, CreateReportRequest request, ModerationService moderation, HttpContext http, CancellationToken ct) =>
                ReportAsync(communityId, ReportTarget.Post, postId, null, request, moderation, http, ct))
            .RequireCommunityPermission(CommunityPermission.ReportContent)
            .WithName("ReportPost");
        community.MapPost(
                "/posts/{postId:guid}/comments/{commentId:guid}/reports",
                (Guid communityId, Guid postId, Guid commentId, CreateReportRequest request, ModerationService moderation, HttpContext http, CancellationToken ct) =>
                    ReportAsync(communityId, ReportTarget.Comment, postId, commentId, request, moderation, http, ct))
            .RequireCommunityPermission(CommunityPermission.ReportContent)
            .WithName("ReportComment");

        community.MapGet("/reports", ListAsync).RequireCommunityPermission(CommunityPermission.HandleReports).WithName("ListReports");
        community.MapGet("/reports/count", CountAsync).RequireCommunityPermission(CommunityPermission.HandleReports).WithName("CountReports");
        community.MapPost("/reports/resolve", ResolveAsync).RequireCommunityPermission(CommunityPermission.HandleReports).WithName("ResolveReports");

        community.MapPut("/posts/{postId:guid}/hidden", (Guid communityId, Guid postId, ModerationService moderation, HttpContext http, CancellationToken ct) =>
                SetHiddenAsync(communityId, ReportTarget.Post, postId, null, true, moderation, http, ct))
            .RequireCommunityPermission(CommunityPermission.HandleReports)
            .WithName("HidePost");
        community.MapDelete("/posts/{postId:guid}/hidden", (Guid communityId, Guid postId, ModerationService moderation, HttpContext http, CancellationToken ct) =>
                SetHiddenAsync(communityId, ReportTarget.Post, postId, null, false, moderation, http, ct))
            .RequireCommunityPermission(CommunityPermission.HandleReports)
            .WithName("UnhidePost");
        community.MapPut(
                "/posts/{postId:guid}/comments/{commentId:guid}/hidden",
                (Guid communityId, Guid postId, Guid commentId, ModerationService moderation, HttpContext http, CancellationToken ct) =>
                    SetHiddenAsync(communityId, ReportTarget.Comment, postId, commentId, true, moderation, http, ct))
            .RequireCommunityPermission(CommunityPermission.HandleReports)
            .WithName("HideComment");
        community.MapDelete(
                "/posts/{postId:guid}/comments/{commentId:guid}/hidden",
                (Guid communityId, Guid postId, Guid commentId, ModerationService moderation, HttpContext http, CancellationToken ct) =>
                    SetHiddenAsync(communityId, ReportTarget.Comment, postId, commentId, false, moderation, http, ct))
            .RequireCommunityPermission(CommunityPermission.HandleReports)
            .WithName("UnhideComment");

        return app;
    }

    private static async Task<IResult> ReportAsync(
        Guid communityId, ReportTarget target, Guid postId, Guid? commentId, CreateReportRequest request, ModerationService moderation, HttpContext http,
        CancellationToken ct)
    {
        if (!TryParseName<ReportReason>(request.Reason, out var reason))
        {
            return Invalid();
        }

        return ToResult(await moderation.ReportAsync(http.GetCurrentUser(), communityId, target, postId, commentId, reason, request.Note, ct), Results.NoContent());
    }

    private static async Task<IResult> ListAsync(Guid communityId, ModerationService moderation, HttpContext http, CancellationToken ct)
    {
        var queue = await moderation.ListQueueAsync(http.GetCurrentUser(), communityId, ct);
        return queue is null
            ? Forbidden()
            : Results.Ok(queue.Select(i => new ReportQueueItemResponse(
                i.TargetType.ToString(),
                i.TargetId,
                i.PostId,
                i.PostTitle,
                i.CommentText,
                i.AuthorId,
                i.AuthorName,
                i.IsHidden,
                i.Reports.Count,
                [.. i.Reports.GroupBy(r => r.Reason).OrderByDescending(g => g.Count()).Select(g => new ReportReasonCount(g.Key.ToString(), g.Count()))],
                [.. i.Reports.Select(r => r.Note).OfType<string>()],
                i.Reports.Min(r => r.CreatedAt))).ToList());
    }

    private static async Task<IResult> CountAsync(Guid communityId, ModerationService moderation, HttpContext http, CancellationToken ct) =>
        await moderation.CountQueueAsync(http.GetCurrentUser(), communityId, ct) is { } open ? Results.Ok(new ReportCountResponse(open)) : Forbidden();

    private static async Task<IResult> ResolveAsync(
        Guid communityId, ResolveReportRequest request, ModerationService moderation, HttpContext http, CancellationToken ct)
    {
        if (!TryParseName<ReportTarget>(request.TargetType, out var target)
            || !TryParseName<ModerationAction>(request.Action, out var action)
            || (target == ReportTarget.Comment && request.CommentId is null))
        {
            return Invalid();
        }

        var status = await moderation.ResolveAsync(
            http.GetCurrentUser(), communityId, target, request.PostId, target == ReportTarget.Comment ? request.CommentId : null, action, request.Warning, ct);
        return ToResult(status, Results.NoContent());
    }

    private static async Task<IResult> SetHiddenAsync(
        Guid communityId, ReportTarget target, Guid postId, Guid? commentId, bool hidden, ModerationService moderation, HttpContext http, CancellationToken ct) =>
        ToResult(await moderation.SetHiddenAsync(http.GetCurrentUser(), communityId, target, postId, commentId, hidden, ct), Results.NoContent());

    private static IResult Forbidden() => Results.Problem(title: "Only moderators can do this.", statusCode: StatusCodes.Status403Forbidden);

    private static IResult Invalid() => Results.Problem(
        title: $"Give a reason ({string.Join(", ", ReportReasons.All)}); \"Other\" needs a note of at most 500 characters. A warning has at most 200.",
        statusCode: StatusCodes.Status400BadRequest);

    private static IResult ToResult(ModerationStatus status, IResult ok) => status switch
    {
        ModerationStatus.Ok => ok,
        ModerationStatus.Invalid => Invalid(),
        ModerationStatus.Forbidden => Forbidden(),
        ModerationStatus.Conflict => Results.Problem(
            title: "You already reported this, or it is your own.", statusCode: StatusCodes.Status409Conflict, type: "https://cone/errors/report-conflict"),
        _ => Results.NotFound(),
    };

    // Only the documented names ("Spam", "Hide"...): Enum.TryParse would also take numbers such as "1".
    private static bool TryParseName<T>(string? value, out T result)
        where T : struct, Enum
    {
        result = default;
        return value is not null && Enum.GetNames<T>().Contains(value, StringComparer.Ordinal) && Enum.TryParse(value, ignoreCase: false, out result);
    }
}
