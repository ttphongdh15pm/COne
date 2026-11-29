using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Communities;
using COne.Contracts.Posts;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace COne.Api.IntegrationTests;

/// <summary>New posts reach members in realtime through the feed hub (CT-030).</summary>
[Trait("Category", "Integration")]
public sealed class FeedHubTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Uri Url(string path) => new(path, UriKind.Relative);

    private async Task<HubConnection> ConnectAsync(string token)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, FeedHubContract.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
        await connection.StartAsync();
        return connection;
    }

    private static string NewToken() =>
        TestTokens.Create($"sub-{Guid.NewGuid():N}", $"user-{Guid.NewGuid():N}@tma.com.vn", "Feed User");

    [Fact]
    public async Task Members_receive_published_updated_and_deleted_posts()
    {
        var ownerToken = NewToken();
        var memberToken = NewToken();
        using var owner = factory.CreateClient();
        owner.DefaultRequestHeaders.Authorization = new("Bearer", ownerToken);
        using var member = factory.CreateClient();
        member.DefaultRequestHeaders.Authorization = new("Bearer", memberToken);
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Live", null, CommunityVisibilities.Public));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();
        (await member.PostAsync(Url($"/api/communities/{community.Id}/join"), null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var connection = await ConnectAsync(memberToken);
        var events = new List<FeedEvent>();
        var received = new SemaphoreSlim(0);
        connection.On<FeedEvent>(FeedHubContract.PostEvent, e =>
        {
            lock (events)
            {
                events.Add(e);
            }

            received.Release();
        });
        await connection.InvokeAsync(FeedHubContract.JoinCommunity, community.Id);

        using var draftResponse = await owner.PostAsJsonAsync(
            Url($"/api/communities/{community.Id}/channels/{community.DefaultChannelId}/posts"), new CreatePostRequest("Live news", "<p>now</p>"));
        var draft = (await draftResponse.Content.ReadFromJsonAsync<PostResponse>()).ShouldNotBeNull();
        (await owner.PutAsJsonAsync(Url($"/api/communities/{community.Id}/posts/{draft.Id}"), new UpdatePostRequest("Live news!", null))).EnsureSuccessStatusCode();
        (await owner.PostAsync(Url($"/api/communities/{community.Id}/posts/{draft.Id}/publish"), null)).EnsureSuccessStatusCode();
        (await received.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeTrue("the published event did not arrive");
        (await owner.PutAsJsonAsync(Url($"/api/communities/{community.Id}/posts/{draft.Id}"), new UpdatePostRequest("Live news (fixed)", null))).EnsureSuccessStatusCode();
        (await received.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeTrue("the updated event did not arrive");
        (await owner.DeleteAsync(Url($"/api/communities/{community.Id}/posts/{draft.Id}"))).EnsureSuccessStatusCode();
        (await received.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeTrue("the deleted event did not arrive");

        // Saving the draft before publishing sent nothing: drafts are private.
        lock (events)
        {
            events.Select(e => e.Kind).ShouldBe([FeedEventKinds.Published, FeedEventKinds.Updated, FeedEventKinds.Deleted]);
            events.ShouldAllBe(e => e.PostId == draft.Id && e.CommunityId == community.Id);
        }
    }

    [Fact]
    public async Task Outsiders_cannot_follow_a_private_community()
    {
        using var owner = factory.CreateNewUserClient();
        using var created = await owner.PostAsJsonAsync(Url("/api/communities"), new CreateCommunityRequest("Closed", null, CommunityVisibilities.Private));
        var community = (await created.Content.ReadFromJsonAsync<CommunityResponse>()).ShouldNotBeNull();

        await using var connection = await ConnectAsync(NewToken());

        await Should.ThrowAsync<HubException>(() => connection.InvokeAsync(FeedHubContract.JoinCommunity, community.Id));
    }

    [Fact]
    public async Task The_hub_needs_a_signed_in_user()
    {
        await Should.ThrowAsync<HttpRequestException>(() => ConnectAsync("not-a-token"));
    }
}
