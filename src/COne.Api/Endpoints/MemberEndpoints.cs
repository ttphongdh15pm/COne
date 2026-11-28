using COne.Api.Authorization;
using COne.Application.Communities;
using COne.Contracts.Communities;
using COne.Domain.Communities;

namespace COne.Api.Endpoints;

/// <summary>Members, invitations and join requests (FR-12, CT-022).</summary>
public static class MemberEndpoints
{
    public static IEndpointRouteBuilder MapMemberEndpoints(this IEndpointRouteBuilder app)
    {
        var community = app.MapGroup("/api/communities/{communityId:guid}").WithTags("Members").RequireAuthorization();

        community.MapGet("/members", ListMembersAsync).RequireCommunityPermission(CommunityPermission.ReadPosts).WithName("ListMembers");
        community.MapPut("/members/{userId:guid}/role", ChangeRoleAsync).RequireCommunityPermission(CommunityPermission.ChangeRoles).WithName("ChangeMemberRole");
        community.MapDelete("/members/{userId:guid}", RemoveMemberAsync).RequireCommunityPermission(CommunityPermission.ManageMembers).WithName("RemoveMember");
        community.MapPost("/leave", LeaveAsync).RequireCommunityPermission(CommunityPermission.Leave).WithName("LeaveCommunity");

        community.MapGet("/invitations", ListInvitationsAsync).RequireCommunityPermission(CommunityPermission.ManageMembers).WithName("ListInvitations");
        community.MapPost("/invitations", InviteAsync).RequireCommunityPermission(CommunityPermission.ManageMembers).WithName("InviteMembers");
        community.MapDelete("/invitations/{invitationId:guid}", CancelInvitationAsync)
            .RequireCommunityPermission(CommunityPermission.ManageMembers).WithName("CancelInvitation");

        community.MapGet("/join-requests", ListJoinRequestsAsync).RequireCommunityPermission(CommunityPermission.ManageMembers).WithName("ListJoinRequests");
        community.MapPost("/join-requests", RequestToJoinAsync).RequireCommunityPermission(CommunityPermission.RequestToJoin).WithName("RequestToJoin");
        community.MapPost("/join-requests/{requestId:guid}/approve", (Guid communityId, Guid requestId, MemberService s, HttpContext h, CancellationToken ct) =>
                DecideAsync(communityId, requestId, approve: true, s, h, ct))
            .RequireCommunityPermission(CommunityPermission.ManageMembers).WithName("ApproveJoinRequest");
        community.MapPost("/join-requests/{requestId:guid}/reject", (Guid communityId, Guid requestId, MemberService s, HttpContext h, CancellationToken ct) =>
                DecideAsync(communityId, requestId, approve: false, s, h, ct))
            .RequireCommunityPermission(CommunityPermission.ManageMembers).WithName("RejectJoinRequest");

        var mine = app.MapGroup("/api/me/invitations").WithTags("Members").RequireAuthorization().RequireCurrentUser();
        mine.MapGet("/", ListMyInvitationsAsync).WithName("ListMyInvitations");
        mine.MapPost("/{invitationId:guid}/accept", (Guid invitationId, MemberService s, HttpContext h, CancellationToken ct) =>
            RespondAsync(invitationId, accept: true, s, h, ct)).WithName("AcceptInvitation");
        mine.MapPost("/{invitationId:guid}/decline", (Guid invitationId, MemberService s, HttpContext h, CancellationToken ct) =>
            RespondAsync(invitationId, accept: false, s, h, ct)).WithName("DeclineInvitation");

        // People to invite: any signed-in user may look up colleagues by name or email.
        app.MapGet("/api/users", SearchUsersAsync).WithTags("Members").RequireAuthorization().RequireCurrentUser().WithName("SearchUsers");

        return app;
    }

    private static async Task<IResult> ListMembersAsync(
        Guid communityId, string? search, int? page, int? pageSize, MemberService service, CancellationToken cancellationToken)
    {
        var current = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? 20, 1, MemberService.MaxPageSize);
        var result = await service.ListMembersAsync(communityId, search, current, size, cancellationToken);
        var items = result.Items
            .Select(r => new MemberResponse(r.User.Id, r.User.DisplayName, r.User.Email, r.Membership.Role.ToString(), r.Membership.ExpiresAt, r.Membership.JoinedAt))
            .ToList();
        return Results.Ok(new PagedResponse<MemberResponse>(items, result.Total, current, size));
    }

    private static async Task<IResult> ChangeRoleAsync(
        Guid communityId, Guid userId, ChangeRoleRequest request, MemberService service, CancellationToken cancellationToken) =>
        TryParseRole(request.Role, out var role)
            ? ToResult(await service.ChangeRoleAsync(communityId, userId, role, request.ExpiresAt?.ToUniversalTime(), cancellationToken))
            : InvalidRole();

    private static async Task<IResult> RemoveMemberAsync(
        Guid communityId, Guid userId, MemberService service, HttpContext http, CancellationToken cancellationToken) =>
        ToResult(await service.RemoveMemberAsync(http.GetCurrentUser(), communityId, userId, cancellationToken));

    private static async Task<IResult> LeaveAsync(Guid communityId, MemberService service, HttpContext http, CancellationToken cancellationToken) =>
        ToResult(await service.LeaveAsync(http.GetCurrentUser(), communityId, cancellationToken));

    private static async Task<IResult> ListInvitationsAsync(Guid communityId, MemberService service, CancellationToken cancellationToken) =>
        Results.Ok((await service.ListInvitationsAsync(communityId, cancellationToken))
            .Select(r => new InvitationResponse(
                r.Invitation.Id, r.User.Id, r.User.DisplayName, r.User.Email, r.Invitation.Role.ToString(), r.Invitation.ExpiresAt, r.Invitation.CreatedAt))
            .ToList());

    private static async Task<IResult> InviteAsync(
        Guid communityId, InviteMembersRequest request, MemberService service, HttpContext http, CancellationToken cancellationToken)
    {
        if (!TryParseRole(request.Role, out var role))
        {
            return InvalidRole();
        }

        var result = await service.InviteAsync(
            http.GetCurrentUser(), communityId, request.Emails ?? [], role, request.ExpiresAt?.ToUniversalTime(), cancellationToken);
        return result.Status == MemberStatus.Ok
            ? Results.Ok(new InviteMembersResponse(result.Invited, result.NotFound, result.AlreadyMembers, result.AlreadyInvited))
            : ToResult(result.Status);
    }

    private static async Task<IResult> CancelInvitationAsync(
        Guid communityId, Guid invitationId, MemberService service, CancellationToken cancellationToken) =>
        ToResult(await service.CancelInvitationAsync(communityId, invitationId, cancellationToken));

    private static async Task<IResult> ListJoinRequestsAsync(Guid communityId, MemberService service, CancellationToken cancellationToken) =>
        Results.Ok((await service.ListJoinRequestsAsync(communityId, cancellationToken))
            .Select(r => new JoinRequestResponse(r.Request.Id, r.User.Id, r.User.DisplayName, r.User.Email, r.Request.Message, r.Request.CreatedAt))
            .ToList());

    private static async Task<IResult> RequestToJoinAsync(
        Guid communityId, CreateJoinRequestRequest? request, MemberService service, HttpContext http, CancellationToken cancellationToken) =>
        ToResult(await service.RequestToJoinAsync(http.GetCurrentUser(), communityId, request?.Message, cancellationToken));

    private static async Task<IResult> DecideAsync(
        Guid communityId, Guid requestId, bool approve, MemberService service, HttpContext http, CancellationToken cancellationToken) =>
        ToResult(await service.DecideJoinRequestAsync(http.GetCurrentUser(), communityId, requestId, approve, cancellationToken));

    private static async Task<IResult> ListMyInvitationsAsync(MemberService service, HttpContext http, CancellationToken cancellationToken) =>
        Results.Ok((await service.ListMyInvitationsAsync(http.GetCurrentUser(), cancellationToken))
            .Select(r => new MyInvitationResponse(
                r.Invitation.Id, r.Community.Id, r.Community.Name, r.Invitation.Role.ToString(), r.Invitation.ExpiresAt,
                r.InvitedBy.DisplayName, r.Invitation.CreatedAt))
            .ToList());

    private static async Task<IResult> RespondAsync(
        Guid invitationId, bool accept, MemberService service, HttpContext http, CancellationToken cancellationToken) =>
        ToResult(await service.RespondToInvitationAsync(http.GetCurrentUser(), invitationId, accept, cancellationToken));

    private static async Task<IResult> SearchUsersAsync(string? search, MemberService service, CancellationToken cancellationToken) =>
        Results.Ok((await service.SearchUsersAsync(search, 10, cancellationToken))
            .Select(u => new UserSummaryResponse(u.Id, u.DisplayName, u.Email))
            .ToList());

    private static bool TryParseRole(string? value, out MembershipRole role) =>
        Enum.TryParse(value, ignoreCase: true, out role) && Enum.IsDefined(role);

    private static IResult InvalidRole() =>
        Results.Problem(title: "Role must be Owner, Moderator, Member or Guest.", statusCode: StatusCodes.Status400BadRequest);

    private static IResult ToResult(MemberStatus status) => status switch
    {
        MemberStatus.Ok => Results.NoContent(),
        MemberStatus.NotFound => Results.NotFound(),
        MemberStatus.Forbidden => Results.Problem(title: "You may not do this for this member or role.", statusCode: StatusCodes.Status403Forbidden),
        MemberStatus.Conflict => Results.Problem(title: "This is no longer possible.", statusCode: StatusCodes.Status409Conflict),
        MemberStatus.LastOwner => Results.Problem(
            title: "The community needs at least one owner.", statusCode: StatusCodes.Status409Conflict, type: "https://cone/errors/last-owner"),
        _ => Results.Problem(
            title: "Check the input: guests need a future expiry date, other roles none.", statusCode: StatusCodes.Status400BadRequest),
    };
}
