using COne.Domain.Moderation;
using COne.Domain.Posts;

namespace COne.Domain.Tests.Moderation;

public sealed class ContentReportTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 3, 0, 0, TimeSpan.Zero);

    private static ContentReport Create(ReportReason reason = ReportReason.Spam, string? note = null) =>
        ContentReport.Create(Guid.CreateVersion7(), ReportTarget.Post, Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), reason, note, Now);

    [Fact]
    public void Create_opens_the_report()
    {
        var report = Create(note: "  Selling watches ");

        report.Status.ShouldBe(ReportStatus.Open);
        report.Note.ShouldBe("Selling watches");
        report.Outcome.ShouldBeNull();
    }

    [Fact]
    public void Create_needs_a_note_for_another_reason()
    {
        // FR-80: "Other" says nothing on its own.
        Should.Throw<ArgumentException>(() => Create(ReportReason.Other, " "));
        Create(ReportReason.Other, "Wrong channel").Reason.ShouldBe(ReportReason.Other);
    }

    [Fact]
    public void Create_rejects_unknown_reasons_and_long_notes()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Create((ReportReason)42));
        Should.Throw<ArgumentException>(() => Create(note: new string('x', ContentReport.MaxNoteLength + 1)));
    }

    [Theory]
    [InlineData(ModerationOutcome.Kept, false)]
    [InlineData(ModerationOutcome.Hidden, true)]
    [InlineData(ModerationOutcome.Deleted, true)]
    [InlineData(ModerationOutcome.Warned, true)]
    public void ActionTaken_is_all_the_reporter_learns(ModerationOutcome outcome, bool actionTaken)
    {
        var report = Create();

        report.Resolve(outcome, Guid.CreateVersion7(), Now);

        report.Status.ShouldBe(ReportStatus.Resolved);
        report.ActionTaken.ShouldBe(actionTaken);
    }

    [Fact]
    public void Resolve_twice_keeps_the_first_decision()
    {
        var report = Create();
        report.Resolve(ModerationOutcome.Hidden, Guid.CreateVersion7(), Now);

        report.Resolve(ModerationOutcome.Kept, Guid.CreateVersion7(), Now.AddMinutes(1));

        report.Outcome.ShouldBe(ModerationOutcome.Hidden);
    }

    [Fact]
    public void A_comment_can_be_hidden_and_shown_again()
    {
        var comment = Comment.Create(Guid.CreateVersion7(), null, Guid.CreateVersion7(), "<p>Off topic</p>", Now);
        var moderator = Guid.CreateVersion7();

        comment.Hide(moderator, Now);
        comment.IsHidden.ShouldBeTrue();
        comment.HiddenBy.ShouldBe(moderator);

        comment.Unhide();
        comment.IsHidden.ShouldBeFalse();
        comment.HiddenBy.ShouldBeNull();
    }
}
