using System.Net;
using System.Net.Http.Json;
using System.Text;
using COne.Contracts.Communities;
using COne.Contracts.Posts;

namespace COne.Api.IntegrationTests;

/// <summary>"Read" confirmation, read statistics, reminders and CSV (CT-032, FR-23).</summary>
[Trait("Category", "Integration")]
public sealed class PostReadTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private sealed record Setup(HttpClient Owner, HttpClient Member, HttpClient Other, CommunityResponse Community, Guid MemberId) : IDisposable
    {
        public Uri Posts(string suffix = "") => Url($"/api/communities/{Community.Id}/posts{suffix}");

        public void Dispose()
        {
            Owner.Dispose();
            Member.Dispose();
            Other.Dispose();
        }
    }

    private async Task<Setup> SetupAsync()
    {
        var owner = factory.CreateNewUserClient();
        var member = factory.CreateClientFor($"sub-{Guid.NewGuid():N}", $"an-{Guid.NewGuid():N}@tma.com.vn", "=An, \"the reader\"");
        var other = factory.CreateNewUserClient();
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Reads", null, CommunityVisibilities.Public));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        foreach (var client in new[] { member, other })
        {
            (await client.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var memberId = (await member.GetFromJsonAsync<COne.Contracts.Users.MeResponse>(Url("/api/me"))).ShouldNotBeNull().Id;
        return new Setup(owner, member, other, community, memberId);
    }

    private static async Task<PostResponse> PublishAsync(Setup s, bool requiresConfirmation)
    {
        using var created = await s.Owner.PostAsJsonAsync(
            Url($"/api/communities/{s.Community.Id}/channels/{s.Community.DefaultChannelId}/posts"),
            new CreatePostRequest("Safety rules", "<p>Read me</p>", requiresConfirmation));
        var draft = (await created.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        draft.RequiresReadConfirmation.ShouldBe(requiresConfirmation);
        using var published = await s.Owner.PostAsync(s.Posts($"/{draft.Id}/publish"), null);
        return (await published.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
    }

    private static async Task<ReadStatsResponse> StatsAsync(Setup s, Guid postId) =>
        (await s.Owner.GetFromJsonAsync<ReadStatsResponse>(s.Posts($"/{postId}/reads"))).ShouldNotBeNull();

    [Fact]
    public async Task Readers_confirm_once_and_the_author_sees_who_did()
    {
        using var s = await SetupAsync();
        var post = await PublishAsync(s, requiresConfirmation: true);

        var feed = (await s.Member.GetFromJsonAsync<PagedResponse<PostResponse>>(s.Posts())).ShouldNotBeNull();
        var seen = feed.Items.ShouldHaveSingleItem();
        seen.RequiresReadConfirmation.ShouldBeTrue();
        seen.ConfirmedByMe.ShouldBeFalse();
        seen.CanViewReadStats.ShouldBeFalse();

        using var confirm = await s.Member.PostAsync(s.Posts($"/{post.Id}/confirm"), null);
        using var again = await s.Member.PostAsync(s.Posts($"/{post.Id}/confirm"), null);

        (await confirm.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull().ConfirmedByMe.ShouldBeTrue();
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
        var stats = await StatsAsync(s, post.Id);
        stats.Audience.ShouldBe(2);
        stats.Viewed.ShouldBe(1);
        stats.Confirmed.ShouldBe(1);
        stats.NotConfirmed.ShouldHaveSingleItem().ViewedAt.ShouldBeNull();
        (await s.Owner.GetFromJsonAsync<PostResponse>(s.Posts($"/{post.Id}"))).ShouldNotBeNull().CanViewReadStats.ShouldBeTrue();
    }

    [Fact]
    public async Task Posts_without_the_option_cannot_be_confirmed()
    {
        using var s = await SetupAsync();
        var post = await PublishAsync(s, requiresConfirmation: false);

        using var confirm = await s.Member.PostAsync(s.Posts($"/{post.Id}/confirm"), null);

        confirm.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task The_option_can_be_turned_on_while_editing()
    {
        using var s = await SetupAsync();
        var post = await PublishAsync(s, requiresConfirmation: false);

        using var edit = await s.Owner.PutAsJsonAsync(s.Posts($"/{post.Id}"), new UpdatePostRequest(post.Title, post.BodyHtml, RequiresReadConfirmation: true));

        (await edit.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull().RequiresReadConfirmation.ShouldBeTrue();
        (await s.Member.PostAsync(s.Posts($"/{post.Id}/confirm"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Readers_do_not_see_statistics()
    {
        using var s = await SetupAsync();
        var post = await PublishAsync(s, requiresConfirmation: true);

        (await s.Member.GetAsync(s.Posts($"/{post.Id}/reads"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await s.Member.GetAsync(s.Posts($"/{post.Id}/reads.csv"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await s.Member.PostAsync(s.Posts($"/{post.Id}/remind"), null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Reminders_reach_those_who_have_not_confirmed_once_a_day()
    {
        using var s = await SetupAsync();
        var post = await PublishAsync(s, requiresConfirmation: true);
        (await s.Member.PostAsync(s.Posts($"/{post.Id}/confirm"), null)).EnsureSuccessStatusCode();

        using var first = await s.Owner.PostAsync(s.Posts($"/{post.Id}/remind"), null);
        using var second = await s.Owner.PostAsync(s.Posts($"/{post.Id}/remind"), null);

        var sent = (await first.Content.ReadFromJsonAsync<ReminderResponse>()).ShouldNotBeNull();
        sent.Reminded.ShouldBe(1);
        sent.NextReminderAt.ShouldNotBeNull();
        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.Content.ReadAsStringAsync()).ShouldContain("nextReminderAt");
        (await factory.CountNotificationsAsync(s.MemberId, "post.read.reminder")).ShouldBe(0);
        (await StatsAsync(s, post.Id)).NextReminderAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task The_list_exports_as_csv_that_spreadsheets_open_safely()
    {
        using var s = await SetupAsync();
        var post = await PublishAsync(s, requiresConfirmation: true);
        (await s.Member.PostAsync(s.Posts($"/{post.Id}/confirm"), null)).EnsureSuccessStatusCode();

        using var response = await s.Owner.GetAsync(s.Posts($"/{post.Id}/reads.csv"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("text/csv");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        bytes.Take(3).ShouldBe(Encoding.UTF8.GetPreamble());
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        lines[0].ShouldBe("name,email,viewed_at_utc,confirmed_at_utc");
        lines.Length.ShouldBe(3);
        lines.ShouldContain(l => l.StartsWith("\"'=An, \"\"the reader\"\"\",", StringComparison.Ordinal) && l.EndsWith('Z'));
    }
}
