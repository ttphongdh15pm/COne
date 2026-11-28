using COne.Domain.Posts;

namespace COne.Domain.Tests.Posts;

public sealed class PostTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);

    private static Post Draft(string title, Importance importance, bool requiresReadConfirmation = false) =>
        Post.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), title, "body", importance, requiresReadConfirmation, Now);

    [Fact]
    public void CreateDraft_trims_title_and_starts_as_draft()
    {
        var post = Draft("  Holiday schedule  ", Importance.Normal);

        post.Title.ShouldBe("Holiday schedule");
        post.Status.ShouldBe(PostStatus.Draft);
        post.PublishAt.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateDraft_rejects_empty_title(string title)
    {
        Should.Throw<ArgumentException>(() => Draft(title, Importance.Normal));
    }

    [Fact]
    public void CreateDraft_rejects_title_longer_than_limit()
    {
        Should.Throw<ArgumentException>(() => Draft(new string('a', Post.MaxTitleLength + 1), Importance.Normal));
    }

    [Fact]
    public void Urgent_post_always_requires_read_confirmation()
    {
        Draft("Power outage in building A", Importance.Urgent).RequiresReadConfirmation.ShouldBeTrue();
    }

    [Fact]
    public void Normal_post_keeps_read_confirmation_choice()
    {
        Draft("Weekly newsletter", Importance.Normal).RequiresReadConfirmation.ShouldBeFalse();
    }

    [Fact]
    public void Timestamps_must_be_utc()
    {
        var notUtc = new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.FromHours(7));

        Should.Throw<ArgumentException>(() =>
            Post.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "t", "b", Importance.Normal, false, notUtc));
    }

    [Fact]
    public void MarkDeleted_sets_deleted_at()
    {
        var post = Draft("Newsletter", Importance.Normal);

        post.MarkDeleted(Now.AddHours(1));

        post.DeletedAt.ShouldBe(Now.AddHours(1));
    }
}
