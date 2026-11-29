using Bunit;
using COne.Contracts.Notifications;
using COne.Web.Api;
using COne.Web.Components.Pages;
using COne.Web.Localization;
using COne.Web.Tests.Communities;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Notifications;

public sealed class EmailSubscriptionPageTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly TestCulture _culture = new("en");

    public EmailSubscriptionPageTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
        _context.Services.AddSingleton<IConeApiClient>(_api);
        _api.EmailSubscriptions.Add(new EmailSubscriptionResponse("post.important", true));
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    private IRenderedComponent<EmailSubscription> RenderPage(string type)
    {
        _context.Services.GetRequiredService<NavigationManager>().NavigateTo($"notifications/email?type={Uri.EscapeDataString(type)}");
        var page = _context.Render<EmailSubscription>();
        page.WaitForAssertion(() => page.FindAll("#email-question, #email-stopped, #email-not-allowed").Count.ShouldBe(1));
        return page;
    }

    [Fact]
    public void Page_asks_before_stopping_and_changes_nothing_on_open()
    {
        var page = RenderPage("post.important");

        page.Find("#email-question").TextContent.ShouldContain("Important posts");
        _api.EmailSubscriptionChanges.ShouldBeEmpty();
    }

    [Fact]
    public void Stop_unsubscribes_and_offers_to_undo()
    {
        var page = RenderPage("post.important");

        page.Find("#email-stop").Click();

        page.WaitForAssertion(() => page.Find("#email-stopped").TextContent.ShouldContain("no longer"));
        _api.EmailSubscriptionChanges.ShouldBe([("post.important", false)]);

        page.Find("#email-resume").Click();

        page.WaitForAssertion(() => page.Find("#email-stop"));
        _api.EmailSubscriptionChanges.Last().ShouldBe(("post.important", true));
    }

    [Fact]
    public void Urgent_posts_cannot_be_stopped()
    {
        // The Api does not list them (TS-11.4).
        var page = RenderPage("post.urgent");

        page.FindAll("#email-stop").ShouldBeEmpty();
        page.Find("#email-not-allowed").TextContent.ShouldContain("cannot be stopped");
    }
}
