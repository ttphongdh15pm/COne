using COne.Domain.Communities;

namespace COne.Domain.Tests.Communities;

public sealed class SlugTests
{
    [Theory]
    [InlineData("Platform Team", "platform-team")]
    [InlineData("  Caf\u00e9   D\u00e9j\u00e0 vu!  ", "cafe-deja-vu")]
    [InlineData("\u0110\u00f4ng A", "dong-a")]
    [InlineData("R&D / QA", "r-d-qa")]
    [InlineData("!!!", Slug.Fallback)]
    public void From_makes_url_safe_lower_case_slugs(string name, string expected)
    {
        Slug.From(name).ShouldBe(expected);
    }

    [Fact]
    public void From_respects_the_maximum_length()
    {
        Slug.From(new string('a', 300)).Length.ShouldBe(Community.MaxSlugLength);
    }

    [Theory]
    [InlineData(1, "team")]
    [InlineData(2, "team-2")]
    [InlineData(12, "team-12")]
    public void WithSuffix_numbers_duplicates(int number, string expected)
    {
        Slug.WithSuffix("team", number).ShouldBe(expected);
    }

    [Fact]
    public void WithSuffix_stays_within_the_maximum_length()
    {
        Slug.WithSuffix(new string('a', Community.MaxSlugLength), 7).Length.ShouldBe(Community.MaxSlugLength);
    }
}
