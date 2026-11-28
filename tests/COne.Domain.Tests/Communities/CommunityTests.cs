using COne.Domain.Communities;

namespace COne.Domain.Tests.Communities;

public sealed class CommunityTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);

    private static Community Create() =>
        Community.Create("IT", "it", null, CommunityVisibility.Private, Guid.CreateVersion7(), Now);

    [Fact]
    public void Update_changes_name_description_and_visibility()
    {
        var community = Create();

        community.Update("  IT Support  ", "Help desk", CommunityVisibility.Public, Now.AddHours(1));

        community.Name.ShouldBe("IT Support");
        community.Description.ShouldBe("Help desk");
        community.Visibility.ShouldBe(CommunityVisibility.Public);
        community.UpdatedAt.ShouldBe(Now.AddHours(1));
    }

    [Fact]
    public void Update_rejects_empty_name()
    {
        Should.Throw<ArgumentException>(() => Create().Update(" ", null, CommunityVisibility.Public, Now));
    }

    [Fact]
    public void Archive_and_restore()
    {
        var community = Create();

        community.Archive(Now);
        community.IsArchived.ShouldBeTrue();

        community.Restore(Now);
        community.IsArchived.ShouldBeFalse();
    }
}
