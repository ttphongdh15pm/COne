using COne.Domain.Communities;
using COne.Domain.Users;
using COne.Infrastructure.Persistence;
using COne.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace COne.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public sealed class CommunityAccessReaderTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("docker.io/library/postgres:17").Build();
    private User _member = null!; // Set in InitializeAsync, which xUnit runs before every test.
    private User _outsider = null!; // Set in InitializeAsync.
    private Community _community = null!; // Set in InitializeAsync.
    private Channel _channel = null!; // Set in InitializeAsync.
    private Channel _otherCommunityChannel = null!; // Set in InitializeAsync.

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        _member = User.Create("sub-member", "member@tma.com.vn", "Member", Now);
        _outsider = User.Create("sub-outsider", "outsider@tma.com.vn", "Outsider", Now);
        _community = Community.Create("IT", "it", null, CommunityVisibility.Private, _member.Id, Now);
        var other = Community.Create("HR", "hr", null, CommunityVisibility.Public, _member.Id, Now);
        _channel = Channel.Create(_community.Id, Channel.DefaultName, true, membersCanPost: true, 0, Now);
        _otherCommunityChannel = Channel.Create(other.Id, Channel.DefaultName, true, false, 0, Now);
        var membership = Membership.Create(_community.Id, _member.Id, MembershipRole.Member, null, Now);

        context.AddRange(_member, _outsider, _community, other, _channel, _otherCommunityChannel, membership);
        await context.SaveChangesAsync();
    }

    public Task DisposeAsync() => _database.DisposeAsync().AsTask();

    [Fact]
    public async Task Member_gets_role_visibility_and_channel_flag()
    {
        await using var context = CreateContext();

        var access = await new CommunityAccessReader(context).GetAsync(_member.Id, _community.Id, _channel.Id, CancellationToken.None);

        access.ShouldNotBeNull();
        access.Visibility.ShouldBe(CommunityVisibility.Private);
        access.Role.ShouldBe(MembershipRole.Member);
        access.ChannelAllowsMembersToPost.ShouldBeTrue();
    }

    [Fact]
    public async Task Outsider_gets_no_role()
    {
        await using var context = CreateContext();

        var access = await new CommunityAccessReader(context).GetAsync(_outsider.Id, _community.Id, null, CancellationToken.None);

        access.ShouldNotBeNull();
        access.Role.ShouldBeNull();
    }

    [Fact]
    public async Task Unknown_community_or_foreign_channel_returns_null()
    {
        await using var context = CreateContext();
        var reader = new CommunityAccessReader(context);

        (await reader.GetAsync(_member.Id, Guid.CreateVersion7(), null, CancellationToken.None)).ShouldBeNull();
        (await reader.GetAsync(_member.Id, _community.Id, _otherCommunityChannel.Id, CancellationToken.None)).ShouldBeNull();
    }

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_database.GetConnectionString()).Options);
}
