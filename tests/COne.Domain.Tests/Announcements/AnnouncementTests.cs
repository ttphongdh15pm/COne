using COne.Domain.Announcements;

namespace COne.Domain.Tests.Announcements;

public sealed class AnnouncementTests
{
    [Fact]
    public void Create_trims_title()
    {
        var announcement = Announcement.Create("  Lịch nghỉ Tết  ", Importance.Normal, requiresReadConfirmation: false);

        announcement.Title.ShouldBe("Lịch nghỉ Tết");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_rejects_empty_title(string title)
    {
        Should.Throw<ArgumentException>(() => Announcement.Create(title, Importance.Normal, requiresReadConfirmation: false));
    }

    [Fact]
    public void Create_rejects_title_longer_than_limit()
    {
        var title = new string('a', Announcement.MaxTitleLength + 1);

        Should.Throw<ArgumentException>(() => Announcement.Create(title, Importance.Normal, requiresReadConfirmation: false));
    }

    [Fact]
    public void Urgent_announcement_always_requires_read_confirmation()
    {
        var announcement = Announcement.Create("Mất điện tòa nhà", Importance.Urgent, requiresReadConfirmation: false);

        announcement.RequiresReadConfirmation.ShouldBeTrue();
    }

    [Fact]
    public void Normal_announcement_keeps_read_confirmation_choice()
    {
        var announcement = Announcement.Create("Bản tin tuần", Importance.Normal, requiresReadConfirmation: false);

        announcement.RequiresReadConfirmation.ShouldBeFalse();
    }
}
