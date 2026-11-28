using COne.Application.Communities;
using COne.Domain.Communities;

namespace COne.Application.Tests.Communities;

public sealed class ChannelServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);
    private static readonly Guid CommunityId = Guid.CreateVersion7();

    private readonly InMemoryChannelRepository _repository = new();
    private readonly ChannelService _service;
    private readonly Channel _general;

    public ChannelServiceTests()
    {
        _service = new ChannelService(_repository, new FixedTime(Now));
        _general = Channel.Create(CommunityId, Channel.DefaultName, isDefault: true, membersCanPost: false, sortOrder: 0, Now);
        _repository.Channels.Add(_general);
    }

    [Fact]
    public async Task CreateAsync_appends_the_channel()
    {
        var outcome = await _service.CreateAsync(CommunityId, " Releases ", membersCanPost: true, CancellationToken.None);

        outcome.Status.ShouldBe(ChannelStatus.Ok);
        outcome.Channel.ShouldNotBeNull();
        outcome.Channel.Name.ShouldBe("Releases");
        outcome.Channel.SortOrder.ShouldBe(1);
        outcome.Channel.MembersCanPost.ShouldBeTrue();
        outcome.Channel.IsDefault.ShouldBeFalse();
    }

    [Theory]
    [InlineData("general")]
    [InlineData(" GENERAL ")]
    public async Task CreateAsync_rejects_duplicate_names_ignoring_case(string name)
    {
        (await _service.CreateAsync(CommunityId, name, false, CancellationToken.None)).Status.ShouldBe(ChannelStatus.DuplicateName);
    }

    [Fact]
    public async Task CreateAsync_rejects_empty_names()
    {
        (await _service.CreateAsync(CommunityId, "  ", false, CancellationToken.None)).Status.ShouldBe(ChannelStatus.Invalid);
    }

    [Fact]
    public async Task UpdateAsync_renames_and_sets_who_can_post()
    {
        var outcome = await _service.UpdateAsync(CommunityId, _general.Id, "Announcements", membersCanPost: true, CancellationToken.None);

        outcome.Status.ShouldBe(ChannelStatus.Ok);
        _general.Name.ShouldBe("Announcements");
        _general.MembersCanPost.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateAsync_keeps_its_own_name_but_not_another_channels()
    {
        var other = (await _service.CreateAsync(CommunityId, "Other", false, CancellationToken.None)).Channel;
        other.ShouldNotBeNull();

        (await _service.UpdateAsync(CommunityId, _general.Id, "general", false, CancellationToken.None)).Status.ShouldBe(ChannelStatus.Ok);
        (await _service.UpdateAsync(CommunityId, other.Id, "General", false, CancellationToken.None)).Status.ShouldBe(ChannelStatus.DuplicateName);
        (await _service.UpdateAsync(CommunityId, Guid.CreateVersion7(), "X", false, CancellationToken.None)).Status.ShouldBe(ChannelStatus.NotFound);
    }

    [Fact]
    public async Task SetArchivedAsync_archives_regular_channels_only()
    {
        var other = (await _service.CreateAsync(CommunityId, "Other", false, CancellationToken.None)).Channel;
        other.ShouldNotBeNull();

        (await _service.SetArchivedAsync(CommunityId, other.Id, true, CancellationToken.None)).Status.ShouldBe(ChannelStatus.Ok);
        other.IsArchived.ShouldBeTrue();
        (await _service.SetArchivedAsync(CommunityId, _general.Id, true, CancellationToken.None)).Status.ShouldBe(ChannelStatus.CannotArchiveDefault);
        _general.IsArchived.ShouldBeFalse();
        (await _service.SetArchivedAsync(CommunityId, other.Id, false, CancellationToken.None)).Status.ShouldBe(ChannelStatus.Ok);
        other.IsArchived.ShouldBeFalse();
    }

    [Fact]
    public async Task ReorderAsync_applies_the_new_order()
    {
        var a = (await _service.CreateAsync(CommunityId, "A", false, CancellationToken.None)).Channel;
        var b = (await _service.CreateAsync(CommunityId, "B", false, CancellationToken.None)).Channel;
        a.ShouldNotBeNull();
        b.ShouldNotBeNull();

        var ordered = await _service.ReorderAsync(CommunityId, [b.Id, _general.Id, a.Id], CancellationToken.None);

        ordered.ShouldNotBeNull();
        ordered.Select(c => c.Id).ShouldBe([b.Id, _general.Id, a.Id]);
        b.SortOrder.ShouldBe(0);
        _general.SortOrder.ShouldBe(1);
        a.SortOrder.ShouldBe(2);
    }

    [Fact]
    public async Task ReorderAsync_requires_every_channel_once()
    {
        var a = (await _service.CreateAsync(CommunityId, "A", false, CancellationToken.None)).Channel;
        a.ShouldNotBeNull();

        (await _service.ReorderAsync(CommunityId, [a.Id], CancellationToken.None)).ShouldBeNull();
        (await _service.ReorderAsync(CommunityId, [a.Id, a.Id], CancellationToken.None)).ShouldBeNull();
        (await _service.ReorderAsync(CommunityId, [a.Id, Guid.CreateVersion7()], CancellationToken.None)).ShouldBeNull();
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class InMemoryChannelRepository : IChannelRepository
    {
        public List<Channel> Channels { get; } = [];

        public Task<IReadOnlyList<Channel>> ListAsync(Guid communityId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Channel>>(
                [.. Channels.Where(c => c.CommunityId == communityId).OrderBy(c => c.SortOrder).ThenBy(c => c.Name)]);

        public void Add(Channel channel) => Channels.Add(channel);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
