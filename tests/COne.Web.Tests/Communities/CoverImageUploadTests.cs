using System.Net;
using Bunit;
using COne.Contracts.Communities;
using COne.Contracts.Files;
using COne.Contracts.Posts;
using COne.Web.Api;
using COne.Web.Components.Communities;
using COne.Web.Localization;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests.Communities;

public sealed class CoverImageUploadTests : IDisposable
{
    private readonly BunitContext _context = new();
    private readonly FakeConeApiClient _api = new();
    private readonly TestCulture _culture;
    private readonly BunitJSModuleInterop _module;

    public CoverImageUploadTests()
    {
        _culture = new TestCulture("en");
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
        _context.Services.AddSingleton<IConeApiClient>(_api);
        _module = _context.JSInterop.SetupModule("./js/cone-upload.js");
        _module.Setup<SelectedFile?>("describe", _ => true).SetResult(new SelectedFile("cover.png", 1234, "image/png"));
    }

    public void Dispose()
    {
        _context.Dispose();
        _culture.Dispose();
    }

    private IRenderedComponent<CoverImageUpload> Render(CommunityResponse community, Action<CommunityResponse>? changed = null) =>
        _context.Render<CoverImageUpload>(p => p
            .Add(c => c.Community, community)
            .Add(c => c.OnChanged, (CommunityResponse c) => changed?.Invoke(c)));

    [Fact]
    public void Picking_a_file_uploads_it_and_saves_the_cover()
    {
        _module.Setup<List<UploadedPartRequest>>("upload", _ => true).SetResult([]);
        CommunityResponse? changed = null;
        var component = Render(FakeConeApiClient.Sample("Team", "Owner"), c => changed = c);

        component.Find("#cover-file").Change(string.Empty);

        component.WaitForAssertion(() => component.Find("#cover-message").TextContent.ShouldContain("updated"));
        var started = _api.CoverStarted.ShouldNotBeNull();
        started.FileName.ShouldBe("cover.png");
        started.SizeBytes.ShouldBe(1234);
        started.ContentType.ShouldBe("image/png");
        var completed = _api.CoverCompleted.ShouldNotBeNull();
        completed.Key.ShouldBe("covers/key.png");
        completed.Parts.ShouldBeNull();
        changed.ShouldNotBeNull().CoverImageUrl.ShouldNotBeNull();
    }

    [Fact]
    public void Too_large_images_are_explained()
    {
        _api.CoverTicket = new ApiResult<UploadTicketResponse>(HttpStatusCode.RequestEntityTooLarge, null);
        var component = Render(FakeConeApiClient.Sample("Team", "Owner"));

        component.Find("#cover-file").Change(string.Empty);

        component.WaitForAssertion(() => component.Find("#cover-message").TextContent.ShouldContain("too large"));
        _api.CoverCompleted.ShouldBeNull();
    }

    [Fact]
    public void A_failed_upload_is_not_completed()
    {
        _module.Setup<List<UploadedPartRequest>>("upload", _ => true).SetException(new Microsoft.JSInterop.JSException("network"));
        var component = Render(FakeConeApiClient.Sample("Team", "Owner"));

        component.Find("#cover-file").Change(string.Empty);

        component.WaitForAssertion(() => component.Find("#cover-message").TextContent.ShouldContain("did not finish"));
        _api.CoverCompleted.ShouldBeNull();
    }

    [Fact]
    public void A_cover_waiting_for_its_virus_scan_says_so_and_can_still_be_removed()
    {
        // CT-104: no picture until the scan is clean, but the owner can take it back.
        var community = FakeConeApiClient.Sample("Team", "Owner") with { CoverScanStatus = FileScanStates.Pending };
        var component = Render(community);

        component.FindAll("#cover-preview").ShouldBeEmpty();
        component.Find("#cover-scan").TextContent.ShouldContain("Checking for viruses");
        component.Find("#cover-remove");
    }

    [Fact]
    public void An_infected_cover_is_reported()
    {
        var component = Render(FakeConeApiClient.Sample("Team", "Owner") with { CoverScanStatus = FileScanStates.Infected });

        component.Find("#cover-scan").TextContent.ShouldContain("virus was found");
        component.Find("#cover-remove");
    }

    [Fact]
    public void Existing_cover_is_shown_and_can_be_removed()
    {
        var community = FakeConeApiClient.Sample("Team", "Owner") with { CoverImageUrl = "https://site.test/cone-uploads/c.png?sig" };
        _api.Community = new ApiResult<CommunityResponse>(HttpStatusCode.OK, community);
        var component = Render(community);

        component.Find("#cover-preview").GetAttribute("src").ShouldBe(community.CoverImageUrl);
        component.Find("#cover-remove").Click();

        component.WaitForAssertion(() => component.Find("#cover-message").TextContent.ShouldContain("removed"));
        _api.Calls.ShouldContain("remove-cover");
    }

    [Fact]
    public void Cards_show_the_cover_image()
    {
        var community = FakeConeApiClient.Sample("Team", null) with { CoverImageUrl = "https://site.test/cone-uploads/c.png?sig" };

        var card = _context.Render<CommunityCard>(p => p.Add(c => c.Community, community));

        card.Find("img.community-cover").GetAttribute("src").ShouldBe(community.CoverImageUrl);
    }
}
