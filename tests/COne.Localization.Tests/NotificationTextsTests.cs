using System.Globalization;

namespace COne.Localization.Tests;

public sealed class NotificationTextsTests
{
    public static TheoryData<string, string> TypesAndLanguages()
    {
        var data = new TheoryData<string, string>();
        foreach (var type in NotificationTexts.KnownTypes)
        {
            foreach (var culture in Languages.Supported)
            {
                data.Add(type, culture.Name);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(TypesAndLanguages))]
    public void Format_fills_the_template_of_every_type_in_every_language(string type, string language)
    {
        var text = NotificationTexts.Format(type, "Holiday schedule", "HR", CultureInfo.GetCultureInfo(language));

        text.ShouldContain("Holiday schedule");
        text.ShouldNotStartWith("[");
    }

    [Fact]
    public void Format_puts_the_community_into_post_texts()
    {
        NotificationTexts.Format("post.urgent", "Server down", "IT", CultureInfo.GetCultureInfo("en"))
            .ShouldBe("Urgent post in IT: Server down");
        NotificationTexts.Format("post.urgent", "Server down", "IT", CultureInfo.GetCultureInfo("vi"))
            .ShouldBe("Bài khẩn trong IT: Server down");
    }

    [Fact]
    public void Format_shows_the_title_alone_for_an_unknown_type()
    {
        NotificationTexts.Format("something.new", "Hello", null, CultureInfo.GetCultureInfo("en")).ShouldBe("Hello");
    }

    [Fact]
    public void Format_does_not_treat_braces_in_the_title_as_a_template()
    {
        NotificationTexts.Format("comment.mention", "Use {0} wisely", null, CultureInfo.GetCultureInfo("en"))
            .ShouldBe("You were mentioned in a comment on \"Use {0} wisely\"");
    }
}
