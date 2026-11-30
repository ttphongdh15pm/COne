using System.Security.Claims;
using COne.Api.Authorization;
using COne.Application.Users;
using COne.Contracts.Users;

namespace COne.Api.Endpoints;

public static class MeEndpoints
{
    public static IEndpointRouteBuilder MapMeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/me").WithTags("Me").RequireAuthorization();

        group.MapGet("/", GetMeAsync).WithName("GetMe");

        return app;
    }

    private static async Task<IResult> GetMeAsync(ClaimsPrincipal principal, UserProvisioning provisioning, CancellationToken cancellationToken)
    {
        var subject = principal.FindFirstValue("sub");
        var email = principal.FindFirstValue("email");
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(email))
        {
            return Results.Problem(
                title: "Token is missing the sub or email claim.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var displayName = principal.FindFirstValue("name") ?? principal.FindFirstValue("preferred_username") ?? email;
        var result = await provisioning.EnsureUserAsync(new ExternalIdentity(subject, email, displayName, CurrentUserResolver.IsSystemAdmin(principal)), cancellationToken);

        if (result.Status == ProvisioningStatus.EmailDomainNotAllowed || result.User is null)
        {
            return Results.Problem(
                title: "Your email domain is not allowed to use this application.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var user = result.User;
        return Results.Ok(new MeResponse(user.Id, user.Email, user.DisplayName, user.Locale, user.TimeZoneId));
    }
}
