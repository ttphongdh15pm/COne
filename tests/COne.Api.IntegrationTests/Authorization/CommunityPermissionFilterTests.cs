using System.Security.Claims;
using COne.Api.Authorization;
using COne.Application.Authorization;
using COne.Application.Users;
using COne.Domain.Communities;
using COne.Domain.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;

namespace COne.Api.IntegrationTests.Authorization;

/// <summary>Fast tests of the shared filter with in-memory fakes (no database).</summary>
public sealed class CommunityPermissionFilterTests
{
    private static readonly Guid CommunityId = Guid.CreateVersion7();

    private static ClaimsPrincipal Principal(string email = "user@tma.com.vn", string? realmAccess = null)
    {
        List<Claim> claims = [new("sub", "sub-1"), new("email", email), new("name", "User")];
        if (realmAccess is not null)
        {
            claims.Add(new Claim("realm_access", realmAccess));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static async Task<(object? Result, bool NextCalled, HttpContext Http)> Invoke(
        CommunityPermission permission, CommunityAccess? access, ClaimsPrincipal user, string? communityRouteValue = null)
    {
        var services = new ServiceCollection()
            .AddSingleton<TimeProvider>(TimeProvider.System)
            .AddSingleton<IUserRepository, InMemoryUsers>()
            .AddSingleton(new EmailDomainPolicy(["tma.com.vn"]))
            .AddScoped<UserProvisioning>()
            .AddScoped<CurrentUserResolver>()
            .AddSingleton<ICommunityAccessReader>(new FixedAccessReader(access))
            .AddScoped<CommunityAuthorizer>()
            .BuildServiceProvider();

        var http = new DefaultHttpContext { RequestServices = services, User = user };
        http.Request.RouteValues[CommunityPermissionFilter.CommunityIdRouteKey] = communityRouteValue ?? CommunityId.ToString();

        var nextCalled = false;
        var result = await new CommunityPermissionFilter(permission).InvokeAsync(
            EndpointFilterInvocationContext.Create(http),
            _ =>
            {
                nextCalled = true;
                return ValueTask.FromResult<object?>("ok");
            });
        return (result, nextCalled, http);
    }

    [Fact]
    public async Task Allowed_request_reaches_the_endpoint_with_the_current_user()
    {
        var (result, nextCalled, http) = await Invoke(
            CommunityPermission.ReadPosts, new CommunityAccess(CommunityVisibility.Private, MembershipRole.Member, null, false), Principal());

        nextCalled.ShouldBeTrue();
        result.ShouldBe("ok");
        http.GetCurrentUser().IsSystemAdmin.ShouldBeFalse();
    }

    [Fact]
    public async Task Missing_permission_returns_403()
    {
        var (result, nextCalled, _) = await Invoke(
            CommunityPermission.EditCommunity, new CommunityAccess(CommunityVisibility.Private, MembershipRole.Member, null, false), Principal());

        nextCalled.ShouldBeFalse();
        result.ShouldBeOfType<ProblemHttpResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task Hidden_or_missing_community_returns_404()
    {
        var (hidden, _, _) = await Invoke(
            CommunityPermission.ReadPosts, new CommunityAccess(CommunityVisibility.InviteOnly, null, null, false), Principal());
        var (missing, _, _) = await Invoke(CommunityPermission.ReadPosts, null, Principal());
        var (badRoute, _, _) = await Invoke(CommunityPermission.ReadPosts, null, Principal(), communityRouteValue: "not-a-guid");

        hidden.ShouldBeOfType<NotFound>();
        missing.ShouldBeOfType<NotFound>();
        badRoute.ShouldBeOfType<NotFound>();
    }

    [Fact]
    public async Task Email_outside_allowed_domains_returns_403()
    {
        var (result, nextCalled, _) = await Invoke(
            CommunityPermission.ReadPosts, new CommunityAccess(CommunityVisibility.Public, null, null, false), Principal("x@gmail.com"));

        nextCalled.ShouldBeFalse();
        result.ShouldBeOfType<ProblemHttpResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task Keycloak_admin_role_bypasses_community_roles()
    {
        var (_, nextCalled, http) = await Invoke(
            CommunityPermission.EditCommunity,
            new CommunityAccess(CommunityVisibility.InviteOnly, null, null, false),
            Principal(realmAccess: """{"roles":["offline_access","cone-admin"]}"""));

        nextCalled.ShouldBeTrue();
        http.GetCurrentUser().IsSystemAdmin.ShouldBeTrue();
    }

    [Theory]
    [InlineData("""{"roles":["offline_access"]}""")]
    [InlineData("""{"roles":"cone-admin"}""")]
    [InlineData("not json")]
    public void Other_or_malformed_realm_roles_are_not_admin(string realmAccess)
    {
        CurrentUserResolver.IsSystemAdmin(Principal(realmAccess: realmAccess)).ShouldBeFalse();
    }

    private sealed class FixedAccessReader(CommunityAccess? access) : ICommunityAccessReader
    {
        public Task<CommunityAccess?> GetAsync(Guid userId, Guid communityId, Guid? channelId, CancellationToken cancellationToken) =>
            Task.FromResult(access);
    }

    private sealed class InMemoryUsers : IUserRepository
    {
        private readonly List<User> _users = [];

        public Task<User?> FindByExternalIdAsync(string externalId, CancellationToken cancellationToken) =>
            Task.FromResult(_users.FirstOrDefault(u => u.ExternalId == externalId));

        public Task<IReadOnlyList<User>> ListByExternalIdsAsync(IReadOnlyCollection<string> externalIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<User>>([.. _users.Where(u => externalIds.Contains(u.ExternalId))]);

        public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_users.FirstOrDefault(u => u.Id == id));

        public void Add(User user) => _users.Add(user);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
