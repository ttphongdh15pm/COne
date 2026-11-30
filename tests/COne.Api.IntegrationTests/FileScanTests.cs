using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using COne.Application.Files;
using COne.Contracts.Communities;
using COne.Contracts.Files;
using COne.Contracts.Posts;
using COne.Contracts.Users;
using COne.Domain.Files;
using COne.Infrastructure.Persistence;
using COne.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace COne.Api.IntegrationTests;

/// <summary>Virus scanning of uploads (CT-104, NFR-01, TS-16): no download before a clean scan.</summary>
[Trait("Category", "Integration")]
public sealed class FileScanTests(ApiFactory factory) : IClassFixture<ApiFactory>, IDisposable
{
    private const string AdminRole = "cone-admin";

    private static Uri Url(string path) => new(path, UriKind.Relative);

    public void Dispose()
    {
        factory.Scans.Inline = true;
        factory.Scanner.Fail = false;
    }

    private sealed record Setup(HttpClient Owner, MeResponse Me, CommunityResponse Community, PostResponse Draft) : IDisposable
    {
        public void Dispose() => Owner.Dispose();
    }

    private async Task<Setup> DraftAsync()
    {
        var owner = factory.CreateNewUserClient();
        var me = (await owner.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull();
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Scanned", null, CommunityVisibilities.Public));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        using var draftResponse = await owner.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/channels/{community.DefaultChannelId}/posts"), new CreatePostRequest("Files", "<p>See attached</p>"));
        var draft = (await draftResponse.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        return new Setup(owner, me, community, draft);
    }

    private static Uri PostUrl(Setup s, string suffix = "") => Url($"/api/communities/{s.Community.Id}/posts/{s.Draft.Id}{suffix}");

    private async Task<(string Key, PostResponse Post, UploadTicketResponse Ticket)> AttachAsync(Setup s, string fileName, string content)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(content);
        using var start = await s.Owner.PostAsJsonAsync(PostUrl(s, "/attachments/uploads"), new StartUploadRequest(fileName, "text/plain", bytes.Length));
        start.StatusCode.ShouldBe(HttpStatusCode.OK);
        var ticket = (await start.Content.ReadFromJsonAsync<UploadTicketResponse>()).ShouldNotBeNull();
        using (var browser = new HttpClient())
        using (var body = new ByteArrayContent(bytes))
        {
            body.Headers.ContentType = MediaTypeHeaderValue.Parse(ticket.ContentType);
            (await browser.PutAsync(ticket.Url.ShouldNotBeNull(), body)).EnsureSuccessStatusCode();
        }

        using var complete = await s.Owner.PostAsJsonAsync(PostUrl(s, "/attachments/uploads/complete"), new CompleteUploadRequest(ticket.Key, null, null, fileName));
        complete.StatusCode.ShouldBe(HttpStatusCode.OK);
        var post = (await complete.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        return (await factory.AttachmentKeyAsync(post.Attachments.Single(a => a.FileName == fileName).Id), post, ticket);
    }

    private static async Task PutAsync(Uri url, string contentType, byte[] bytes)
    {
        using var browser = new HttpClient();
        using var body = new ByteArrayContent(bytes);
        body.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        (await browser.PutAsync(url, body)).EnsureSuccessStatusCode();
    }

    private static async Task<AttachmentResponse> ReadAttachmentAsync(Setup s) =>
        (await s.Owner.GetFromJsonAsync<PostResponse>(PostUrl(s))).ShouldNotBeNull().Attachments.ShouldHaveSingleItem();

    private async Task<FileScan?> FindScanAsync(string key)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().FileScans.AsNoTracking().FirstOrDefaultAsync(f => f.StorageKey == key);
    }

    [Fact]
    public async Task A_file_has_no_download_link_until_its_scan_is_clean()
    {
        factory.Scans.Inline = false;
        using var s = await DraftAsync();

        var (key, uploaded, _) = await AttachAsync(s, "rules.txt", "hello");

        var pending = uploaded.Attachments.ShouldHaveSingleItem();
        pending.ScanStatus.ShouldBe(FileScanStates.Pending);
        pending.DownloadUrl.ShouldBeNull();
        (await ReadAttachmentAsync(s)).DownloadUrl.ShouldBeNull();

        await factory.ScanAsync(key);

        var clean = await ReadAttachmentAsync(s);
        clean.ScanStatus.ShouldBe(FileScanStates.Clean);
        using var browser = new HttpClient();
        (await browser.GetStringAsync(new Uri(clean.DownloadUrl.ShouldNotBeNull()))).ShouldBe("hello");
    }

    [Fact]
    public async Task Uploading_again_to_the_same_url_after_a_clean_scan_changes_nothing_that_is_served()
    {
        using var s = await DraftAsync();
        var (key, _, ticket) = await AttachAsync(s, "notes.txt", "hello");
        key.ShouldNotBe(ticket.Key);

        // The upload URL is still valid: the second PUT lands on the old key, which nothing serves.
        await PutAsync(ticket.Url.ShouldNotBeNull(), ticket.ContentType, System.Text.Encoding.UTF8.GetBytes("EICAR swapped"));

        var attachment = await ReadAttachmentAsync(s);
        using var browser = new HttpClient();
        (await browser.GetStringAsync(new Uri(attachment.DownloadUrl.ShouldNotBeNull()))).ShouldBe("hello");
    }

    [Fact]
    public async Task An_infected_file_is_quarantined_never_downloadable_and_reported_to_the_uploader_and_admins()
    {
        using var admin = factory.CreateNewUserClient(AdminRole);
        var adminMe = (await admin.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull();
        using var s = await DraftAsync();

        var (key, uploaded, _) = await AttachAsync(s, "invoice.txt", "this is EICAR test content");

        var attachment = uploaded.Attachments.ShouldHaveSingleItem();
        attachment.ScanStatus.ShouldBe(FileScanStates.Infected);
        attachment.DownloadUrl.ShouldBeNull();
        (await factory.FindStoredAsync(key)).ShouldBeNull();
        (await factory.FindStoredAsync(key, StorageBucket.Quarantine)).ShouldNotBeNull();
        (await FindScanAsync(key)).ShouldNotBeNull().VirusName.ShouldBe("Eicar-Test-Signature");
        (await factory.CountNotificationsAsync(s.Me.Id, FileScanNotificationTypes.Infected)).ShouldBe(1);
        (await factory.CountNotificationsAsync(adminMe.Id, FileScanNotificationTypes.InfectedAdmin)).ShouldBe(1);
    }

    [Fact]
    public async Task A_community_cover_is_hidden_until_its_scan_is_clean()
    {
        factory.Scans.Inline = false;
        using var s = await DraftAsync();
        using var start = await s.Owner.PostAsJsonAsync(
            Url($"/api/communities/{s.Community.Id}/cover/uploads"), new StartUploadRequest("cover.png", "image/png", 4));
        var ticket = (await start.Content.ReadFromJsonAsync<UploadTicketResponse>()).ShouldNotBeNull();
        using (var browser = new HttpClient())
        using (var body = new ByteArrayContent([1, 2, 3, 4]))
        {
            body.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
            (await browser.PutAsync(ticket.Url.ShouldNotBeNull(), body)).EnsureSuccessStatusCode();
        }

        using var complete = await s.Owner.PostAsJsonAsync(
            Url($"/api/communities/{s.Community.Id}/cover/uploads/complete"), new CompleteUploadRequest(ticket.Key, null, null));
        (await complete.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull().CoverImageUrl.ShouldBeNull();

        await factory.ScanAsync((await factory.CoverKeyAsync(s.Community.Id)).ShouldNotBeNull());

        (await s.Owner.GetFromJsonAsync<CommunityResponse>(Url($"/api/communities/{s.Community.Id}"))).ShouldNotBeNull().CoverImageUrl.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_scan_that_cannot_finish_stays_blocked_until_an_admin_rescans_it()
    {
        factory.Scans.Inline = false;
        factory.Scanner.Fail = true;
        using var admin = factory.CreateNewUserClient(AdminRole);
        (await admin.GetFromJsonAsync<MeResponse>(Url("/api/me"))).ShouldNotBeNull();
        using var s = await DraftAsync();
        var (key, _, _) = await AttachAsync(s, "big.txt", "hello");

        for (var attempt = 1; attempt < FileScanJob.MaxAttempts; attempt++)
        {
            await Should.ThrowAsync<IOException>(() => factory.ScanAsync(key));
        }

        await factory.ScanAsync(key);

        var failed = await ReadAttachmentAsync(s);
        failed.ScanStatus.ShouldBe(FileScanStates.Failed);
        failed.DownloadUrl.ShouldBeNull();

        using (var notAdmin = await s.Owner.GetAsync(Url("/api/admin/file-scans?status=Failed")))
        {
            notAdmin.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using (var notAllowed = await s.Owner.PostAsJsonAsync(Url("/api/admin/file-scans/rescan"), new RescanFileRequest(key)))
        {
            notAllowed.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var blocked = (await admin.GetFromJsonAsync<List<FileScanResponse>>(Url("/api/admin/file-scans?status=Failed"))).ShouldNotBeNull();
        blocked.ShouldContain(f => f.StorageKey == key && f.FileName == "big.txt" && f.LastError == nameof(IOException));

        factory.Scanner.Fail = false;
        using (var rescan = await admin.PostAsJsonAsync(Url("/api/admin/file-scans/rescan"), new RescanFileRequest(key)))
        {
            rescan.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        }

        await factory.ScanAsync(key);

        (await ReadAttachmentAsync(s)).DownloadUrl.ShouldNotBeNull();
    }

    [Fact]
    public async Task Files_from_before_scanning_get_a_scan_and_are_blocked_until_then()
    {
        factory.Scans.Inline = false;
        using var s = await DraftAsync();
        var (key, _, _) = await AttachAsync(s, "old.txt", "hello");

        // As if it was uploaded before CT-104: no scan row at all.
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await context.FileScans.Where(f => f.StorageKey == key).ExecuteDeleteAsync();
        }

        (await ReadAttachmentAsync(s)).DownloadUrl.ShouldBeNull();

        using (var scope = factory.Services.CreateScope())
        {
            var added = await new FileScanRepository(scope.ServiceProvider.GetRequiredService<AppDbContext>())
                .AddMissingAsync(TimeProvider.System.GetUtcNow(), CancellationToken.None);
            added.ShouldBeGreaterThanOrEqualTo(1);
        }

        (await FindScanAsync(key)).ShouldNotBeNull().Status.ShouldBe(FileScanStatus.Pending);
        await factory.ScanAsync(key);
        (await ReadAttachmentAsync(s)).DownloadUrl.ShouldNotBeNull();
    }
}
