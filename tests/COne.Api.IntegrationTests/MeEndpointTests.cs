using System.Net;
using System.Net.Http.Json;
using COne.Contracts.Users;

namespace COne.Api.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class MeEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task First_call_creates_the_user_and_later_calls_return_the_same_user()
    {
        var subject = $"sub-{Guid.NewGuid():N}";
        using var client = factory.CreateClientFor(subject, $"{subject}@tma.com.vn", "Test User");

        var first = await client.GetFromJsonAsync<MeResponse>(new Uri("/api/me", UriKind.Relative));
        var second = await client.GetFromJsonAsync<MeResponse>(new Uri("/api/me", UriKind.Relative));

        first.ShouldNotBeNull();
        second.ShouldNotBeNull();
        first.Email.ShouldBe($"{subject}@tma.com.vn");
        first.DisplayName.ShouldBe("Test User");
        first.Locale.ShouldBe("vi");
        second.Id.ShouldBe(first.Id);
    }

    [Fact]
    public async Task Email_outside_allowed_domains_is_forbidden()
    {
        using var client = factory.CreateClientFor($"sub-{Guid.NewGuid():N}", "someone@gmail.com");

        using var response = await client.GetAsync(new Uri("/api/me", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Token_signed_by_someone_else_is_rejected()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "not-a-valid-token");

        using var response = await client.GetAsync(new Uri("/api/me", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
