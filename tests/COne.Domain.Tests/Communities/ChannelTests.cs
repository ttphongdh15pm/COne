using COne.Domain.Communities;

namespace COne.Domain.Tests.Communities;

public sealed class ChannelTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);

    private static Channel Create(bool isDefault = false) =>
        Channel.Create(Guid.CreateVersion7(), "News", isDefault, membersCanPost: false, sortOrder: 1, Now);

    [Fact]
    public void Rename_trims_and_validates()
    {
        var channel = Create();

        channel.Rename("  Releases ");

        channel.Name.ShouldBe("Releases");
        Should.Throw<ArgumentException>(() => channel.Rename(" "));
        Should.Throw<ArgumentException>(() => channel.Rename(new string('x', Channel.MaxNameLength + 1)));
    }

    [Fact]
    public void MoveTo_rejects_negative_positions()
    {
        var channel = Create();

        channel.MoveTo(4);

        channel.SortOrder.ShouldBe(4);
        Should.Throw<ArgumentOutOfRangeException>(() => channel.MoveTo(-1));
    }

    [Fact]
    public void Archive_and_restore_a_regular_channel()
    {
        var channel = Create();

        channel.Archive();
        channel.IsArchived.ShouldBeTrue();

        channel.Restore();
        channel.IsArchived.ShouldBeFalse();
    }

    [Fact]
    public void Archive_refuses_the_default_channel()
    {
        Should.Throw<InvalidOperationException>(() => Create(isDefault: true).Archive());
    }
}
