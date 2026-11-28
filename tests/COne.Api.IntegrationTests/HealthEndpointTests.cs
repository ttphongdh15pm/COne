using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace COne.Api.IntegrationTests;

/// <summary>Fast tests: no Docker needed.</summary>
public sealed class HealthEndpointTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Live_endpoint_returns_ok_without_database()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Api_endpoints_require_a_signed_in_user()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/me", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Version_endpoint_returns_a_version()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/meta/version", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("version");
    }
}
