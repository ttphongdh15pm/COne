using COne.Api.Authorization;
using COne.Application.Notifications;
using COne.Contracts.Notifications;

namespace COne.Api.Endpoints;

/// <summary>
/// The signed-in user's notification email (CT-080): which types they still get. A subscription exists by default;
/// DELETE stops the type (the unsubscribe link of an email), PUT starts it again. CT-082 adds the other settings.
/// </summary>
public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/me/email-subscriptions").WithTags("Notifications").RequireAuthorization().RequireCurrentUser();
        group.MapGet("/", ListAsync).WithName("ListEmailSubscriptions");
        group.MapPut("/{type}", (string type, EmailSubscriptionService subscriptions, HttpContext http, CancellationToken ct) =>
            SetAsync(type, true, subscriptions, http, ct)).WithName("SubscribeEmail");
        group.MapDelete("/{type}", (string type, EmailSubscriptionService subscriptions, HttpContext http, CancellationToken ct) =>
            SetAsync(type, false, subscriptions, http, ct)).WithName("UnsubscribeEmail");
        return app;
    }

    private static async Task<IResult> ListAsync(EmailSubscriptionService subscriptions, HttpContext http, CancellationToken ct) =>
        Results.Ok((await subscriptions.ListAsync(http.GetCurrentUser(), ct)).Select(s => new EmailSubscriptionResponse(s.Type, s.Subscribed)).ToList());

    // Unknown types and urgent posts (which cannot be stopped, TS-11.4) are not found.
    private static async Task<IResult> SetAsync(string type, bool subscribed, EmailSubscriptionService subscriptions, HttpContext http, CancellationToken ct) =>
        await subscriptions.SetAsync(http.GetCurrentUser(), type, subscribed, ct) ? Results.NoContent() : Results.NotFound();
}
