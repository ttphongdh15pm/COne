using COne.Domain.Users;

namespace COne.Domain.Tests.Common;

public sealed class GuardTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void User_email_is_stored_lower_case()
    {
        User.Create("sub-1", "An.Nguyen@Company.VN", "An Nguyen", Now).Email.ShouldBe("an.nguyen@company.vn");
    }

    [Fact]
    public void Emoji_text_is_kept_as_unicode()
    {
        var reaction = COne.Domain.Posts.Reaction.Create(
            COne.Domain.Posts.ReactionTarget.Post, Guid.CreateVersion7(), Guid.CreateVersion7(), "👍🏽", Now);

        reaction.Emoji.ShouldBe("👍🏽");
    }
}
