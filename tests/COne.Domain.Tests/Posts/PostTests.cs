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

    [Fact]
    public void Editing_a_draft_does_not_mark_it_edited()
    {
        var post = Draft("Draft", Importance.Normal);

        post.UpdateContent("Draft 2", "<p>new</p>", "new", Now.AddMinutes(1));

        post.Title.ShouldBe("Draft 2");
        post.BodyHtml.ShouldBe("<p>new</p>");
        post.BodyText.ShouldBe("new");
        post.EditedAt.ShouldBeNull();
    }

    [Fact]
    public void Editing_after_publishing_marks_the_post_edited()
    {
        var post = Draft("News", Importance.Normal);
        post.Publish(Now);

        post.UpdateContent("News", "body", "body", Now.AddMinutes(5));
        post.EditedAt.ShouldBeNull();

        post.UpdateContent("News (updated)", "body", "body", Now.AddMinutes(10));
        post.EditedAt.ShouldBe(Now.AddMinutes(10));
    }

    [Fact]
    public void A_post_is_published_once()
    {
        var post = Draft("News", Importance.Normal);
        post.Publish(Now);

        post.IsPublished.ShouldBeTrue();
        post.PublishAt.ShouldBe(Now);
        Should.Throw<InvalidOperationException>(() => post.Publish(Now));
    }

    [Fact]
    public void Body_is_limited()
    {
        var post = Draft("News", Importance.Normal);

        Should.Throw<ArgumentException>(() => post.UpdateContent("News", new string('x', Post.MaxBodyLength + 1), "x", Now));
    }

    [Fact]
    public void Changing_the_cover_after_publishing_marks_the_post_edited()
    {
        var post = Draft("News", Importance.Normal);
        post.SetCoverImage("post-covers/a.png", Now).ShouldBeNull();
        post.EditedAt.ShouldBeNull();
        post.Publish(Now);

        post.SetCoverImage("post-covers/b.png", Now.AddMinutes(1)).ShouldBe("post-covers/a.png");

        post.CoverImageKey.ShouldBe("post-covers/b.png");
        post.EditedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void Scheduling_needs_a_future_time_and_can_be_cancelled()
    {
        var post = Draft("Later", Importance.Normal);

        Should.Throw<ArgumentException>(() => post.Schedule(Now, Now));
        post.Schedule(Now.AddHours(2), Now);

        post.Status.ShouldBe(PostStatus.Scheduled);
        post.PublishAt.ShouldBe(Now.AddHours(2));
        post.IsDueAt(Now.AddHours(1)).ShouldBeFalse();
        post.IsDueAt(Now.AddHours(2)).ShouldBeTrue();

        post.Unschedule(Now.AddMinutes(1));
        post.Status.ShouldBe(PostStatus.Draft);
        post.PublishAt.ShouldBeNull();
    }

    [Fact]
    public void A_due_post_is_published_at_its_planned_time()
    {
        var post = Draft("Later", Importance.Normal);
        post.Schedule(Now.AddHours(2), Now);

        Should.Throw<InvalidOperationException>(() => post.PublishScheduled(Now.AddHours(1)));
        post.PublishScheduled(Now.AddHours(2).AddSeconds(20));

        post.IsPublished.ShouldBeTrue();
        post.PublishAt.ShouldBe(Now.AddHours(2));
        post.EditedAt.ShouldBeNull();
    }

    [Fact]
    public void Expiry_must_come_after_publishing()
    {
        var post = Draft("Later", Importance.Normal);
        post.Schedule(Now.AddDays(1), Now);

        Should.Throw<ArgumentException>(() => post.SetExpiry(Now.AddHours(1), Now));
        post.SetExpiry(Now.AddDays(2), Now);
        Should.Throw<ArgumentException>(() => post.Schedule(Now.AddDays(3), Now));

        post.IsExpiredAt(Now.AddDays(2)).ShouldBeTrue();
        post.IsExpiredAt(Now.AddDays(1)).ShouldBeFalse();
        post.SetExpiry(null, Now);
        post.ExpiresAt.ShouldBeNull();
    }

    [Fact]
    public void Only_published_posts_are_pinned()
    {
        var post = Draft("Pin me", Importance.Normal);

        Should.Throw<InvalidOperationException>(() => post.Pin(Now));
        post.Publish(Now);
        post.Pin(Now);
        post.IsPinned.ShouldBeTrue();
        post.Unpin(Now);
        post.IsPinned.ShouldBeFalse();
    }

    [Fact]
    public void Read_confirmation_can_be_asked_for_and_urgent_posts_always_ask()
    {
        var normal = Draft("Normal", Importance.Normal);
        normal.SetReadConfirmationRequired(true, Now);
        normal.RequiresReadConfirmation.ShouldBeTrue();
        normal.SetReadConfirmationRequired(false, Now);
        normal.RequiresReadConfirmation.ShouldBeFalse();

        var urgent = Draft("Urgent", Importance.Urgent);
        urgent.SetReadConfirmationRequired(false, Now);
        urgent.RequiresReadConfirmation.ShouldBeTrue();
    }

    [Fact]
    public void Reminders_go_out_at_most_once_a_day()
    {
        var post = Draft("Confirm", Importance.Normal, requiresReadConfirmation: true);
        Should.Throw<InvalidOperationException>(() => post.MarkReminderSent(Now));
        post.Publish(Now);

        post.MarkReminderSent(Now);

        post.NextReminderAllowedAt(Now.AddHours(23)).ShouldBe(Now.AddHours(24));
        Should.Throw<InvalidOperationException>(() => post.MarkReminderSent(Now.AddHours(23)));
        post.NextReminderAllowedAt(Now.AddHours(24)).ShouldBeNull();
        post.MarkReminderSent(Now.AddHours(24));
    }

    [Fact]
    public void A_read_is_confirmed_once()
    {
        var read = PostRead.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Now);

        read.Confirm(Now.AddMinutes(1)).ShouldBeTrue();
        read.Confirm(Now.AddMinutes(2)).ShouldBeFalse();
        read.ConfirmedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void SetImportance_urgent_turns_on_read_confirmation()
    {
        var post = Draft("Fire drill", Importance.Normal);

        post.SetImportance(Importance.Urgent, Now.AddMinutes(1));

        post.Importance.ShouldBe(Importance.Urgent);
        post.RequiresReadConfirmation.ShouldBeTrue();
        post.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void SetImportance_lowered_from_urgent_keeps_read_confirmation()
    {
        var post = Draft("Fire drill", Importance.Urgent);

        post.SetImportance(Importance.Important, Now);

        post.Importance.ShouldBe(Importance.Important);
        post.RequiresReadConfirmation.ShouldBeTrue();
    }

    [Fact]
    public void SetImportance_important_does_not_force_read_confirmation()
    {
        var post = Draft("Menu", Importance.Normal);

        post.SetImportance(Importance.Important, Now);

        post.RequiresReadConfirmation.ShouldBeFalse();
    }

    [Fact]
    public void CreateDraft_with_unknown_importance_throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Draft("Odd", (Importance)7));
        Should.Throw<ArgumentOutOfRangeException>(() => Draft("Odd", Importance.Normal).SetImportance((Importance)7, Now));
    }

    [Fact]
    public void Comment_reply_to_a_reply_joins_the_top_level_thread()
    {
        var postId = Guid.CreateVersion7();
        var top = Comment.Create(postId, null, Guid.CreateVersion7(), "<p>a</p>", Now);
        var reply = Comment.Create(postId, top, Guid.CreateVersion7(), "<p>b</p>", Now);

        var deep = Comment.Create(postId, reply, Guid.CreateVersion7(), "<p>c</p>", Now);

        reply.ParentId.ShouldBe(top.Id);
        deep.ParentId.ShouldBe(top.Id);
        Should.Throw<ArgumentException>(() => Comment.Create(Guid.CreateVersion7(), top, Guid.CreateVersion7(), "<p>x</p>", Now));
    }

    [Fact]
    public void Comment_Edit_marks_edited_only_when_the_text_changes()
    {
        var comment = Comment.Create(Guid.CreateVersion7(), null, Guid.CreateVersion7(), "<p>a</p>", Now);

        comment.Edit("<p>a</p>", Now.AddMinutes(1));
        comment.EditedAt.ShouldBeNull();
        comment.Edit("<p>b</p>", Now.AddMinutes(2));

        comment.EditedAt.ShouldBe(Now.AddMinutes(2));
        comment.MarkDeleted(Now.AddMinutes(3));
        comment.IsDeleted.ShouldBeTrue();
        Should.Throw<InvalidOperationException>(() => comment.Edit("<p>c</p>", Now.AddMinutes(4)));
    }

    [Fact]
    public void SetCommentsDisabled_turns_comments_off_and_on()
    {
        var post = Draft("Party", Importance.Normal);

        post.SetCommentsDisabled(true, Now);
        post.CommentsDisabled.ShouldBeTrue();
        post.SetCommentsDisabled(false, Now);

        post.CommentsDisabled.ShouldBeFalse();
    }

    [Theory]
    [InlineData("👍", true)]
    [InlineData("❤️", true)]
    [InlineData("👋🏽", true)]
    [InlineData("👩‍💻", true)]
    [InlineData("🇻🇳", true)]
    [InlineData("1️⃣", true)]
    [InlineData("a", false)]
    [InlineData("lol", false)]
    [InlineData("👍👍", false)]
    [InlineData(" ", false)]
    [InlineData("", false)]
    public void EmojiText_accepts_exactly_one_emoji(string value, bool expected)
    {
        EmojiText.IsSingleEmoji(value).ShouldBe(expected);
    }

    [Fact]
    public void Reaction_Create_rejects_text()
    {
        Should.Throw<ArgumentException>(() => Reaction.Create(ReactionTarget.Post, Guid.CreateVersion7(), Guid.CreateVersion7(), "nice", Now));
        Reaction.Create(ReactionTarget.Comment, Guid.CreateVersion7(), Guid.CreateVersion7(), "🎉", Now).Emoji.ShouldBe("🎉");
    }

    [Fact]
    public void Bookmark_Create_keeps_the_target_and_its_community()
    {
        var user = Guid.CreateVersion7();
        var post = Guid.CreateVersion7();
        var community = Guid.CreateVersion7();

        var bookmark = COne.Domain.Bookmarks.Bookmark.Create(user, COne.Domain.Bookmarks.BookmarkTarget.Post, post, community, Now);

        bookmark.UserId.ShouldBe(user);
        bookmark.TargetId.ShouldBe(post);
        bookmark.CommunityId.ShouldBe(community);
        Should.Throw<ArgumentOutOfRangeException>(() =>
            COne.Domain.Bookmarks.Bookmark.Create(user, (COne.Domain.Bookmarks.BookmarkTarget)9, post, community, Now));
    }
}
