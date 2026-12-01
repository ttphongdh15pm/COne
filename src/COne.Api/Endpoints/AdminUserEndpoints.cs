using COne.Api.Authorization;
using COne.Application.Users;
using COne.Contracts.Communities;
using COne.Contracts.Users;

namespace COne.Api.Endpoints;

/// <summary>
/// User administration for system admins (CT-013, FR-03): the Keycloak accounts, locking and unlocking them, and the Admin
/// role. Keycloak is the source of truth; 503 when COne cannot reach its admin API.
/// </summary>
public static class AdminUserEndpoints
{
    public const int DefaultPageSize = 25;

    public static IEndpointRouteBuilder MapAdminUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/users").WithTags("Administration").RequireAuthorization().RequireCurrentUser();
        group.MapGet("/", ListAsync).WithName("ListUsers");
        group.MapPut("/{id:guid}/locked", (Guid id, UserAdministration admin, HttpContext http, CancellationToken ct) =>
            RunAsync(() => admin.SetLockedAsync(http.GetCurrentUser(), Id(id), locked: true, ct))).WithName("LockUser");
        group.MapDelete("/{id:guid}/locked", (Guid id, UserAdministration admin, HttpContext http, CancellationToken ct) =>
            RunAsync(() => admin.SetLockedAsync(http.GetCurrentUser(), Id(id), locked: false, ct))).WithName("UnlockUser");
        group.MapPut("/{id:guid}/admin", (Guid id, UserAdministration admin, HttpContext http, CancellationToken ct) =>
            RunAsync(() => admin.SetAdminAsync(http.GetCurrentUser(), Id(id), isAdmin: true, ct))).WithName("GrantAdmin");
        group.MapDelete("/{id:guid}/admin", (Guid id, UserAdministration admin, HttpContext http, CancellationToken ct) =>
            RunAsync(() => admin.SetAdminAsync(http.GetCurrentUser(), Id(id), isAdmin: false, ct))).WithName("RevokeAdmin");
        return app;
    }

    // Keycloak ids are lower-case UUIDs, the token's sub as stored in users.external_id.
    private static string Id(Guid id) => id.ToString("D");

    private static async Task<IResult> ListAsync(
        string? search, string? status, int? page, int? pageSize, UserAdministration admin, HttpContext http, CancellationToken ct)
    {
        if (status is { Length: > 0 } && !UserStatuses.All.Contains(status, StringComparer.Ordinal))
        {
            return Results.Problem(title: "Status must be Active or Locked.", statusCode: StatusCodes.Status400BadRequest);
        }

        bool? locked = string.IsNullOrEmpty(status) ? null : status == UserStatuses.Locked;

        var user = http.GetCurrentUser();
        var current = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, UserAdministration.MaxPageSize);
        try
        {
            var result = await admin.ListAsync(user, search, locked, current, size, ct);
            if (result is null)
            {
                return Forbidden();
            }

            var items = result.Items.Select(row => new AdminUserResponse(
                row.Account.ExternalId,
                row.Account.Username,
                row.Account.Email,
                row.Account.DisplayName,
                row.Account.Enabled ? UserStatuses.Active : UserStatuses.Locked,
                row.Account.IsAdmin,
                row.Local is not null,
                row.Local?.Id == user.UserId)).ToList();
            return Results.Ok(new PagedResponse<AdminUserResponse>(items, result.Total, current, size));
        }
        catch (IdentityAdminUnavailableException)
        {
            return Unavailable();
        }
    }

    private static async Task<IResult> RunAsync(Func<Task<UserAdminStatus>> action)
    {
        try
        {
            return await action() switch
            {
                UserAdminStatus.Ok => Results.NoContent(),
                UserAdminStatus.Forbidden => Forbidden(),
                UserAdminStatus.Self => Results.Problem(title: "You cannot lock your own account.", statusCode: StatusCodes.Status409Conflict),
                _ => Results.NotFound(),
            };
        }
        catch (IdentityAdminUnavailableException)
        {
            return Unavailable();
        }
    }

    private static IResult Forbidden() =>
        Results.Problem(title: "Only system admins can manage users.", statusCode: StatusCodes.Status403Forbidden);

    private static IResult Unavailable() =>
        Results.Problem(title: "The account service is not reachable right now.", statusCode: StatusCodes.Status503ServiceUnavailable);
}
