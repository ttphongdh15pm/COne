namespace COne.Localization.Tests;

public sealed class TranslationTests
{
    [Fact]
    public void Every_language_has_exactly_the_keys_of_the_neutral_file()
    {
        var neutralKeys = ResxFiles.Read(ResxFiles.NeutralFile).Keys.Order().ToList();

        ResxFiles.TranslationFiles.ShouldNotBeEmpty();
        foreach (var file in ResxFiles.TranslationFiles)
        {
            var translation = ResxFiles.Read(file);
            translation.Keys.Order().ToList().ShouldBe(neutralKeys);
            translation.Values.ShouldAllBe(v => !string.IsNullOrWhiteSpace(v), $"{Path.GetFileName(file)} has empty translations");
        }
    }

    [Fact]
    public void Every_supported_language_has_a_translation_file_or_is_the_neutral_language()
    {
        foreach (var culture in Languages.Supported.Where(c => c.Name != "en"))
        {
            File.Exists(Path.Combine(ResxFiles.Directory, $"Strings.{culture.Name}.resx")).ShouldBeTrue(culture.Name);
        }
    }

    [Fact]
    public void Every_supported_language_has_a_native_name()
    {
        var neutral = ResxFiles.Read(ResxFiles.NeutralFile);

        foreach (var culture in Languages.Supported)
        {
            neutral.ShouldContainKey($"Language_{culture.Name}");
        }
    }

    [Fact]
    public void Mvp_supports_vietnamese_and_english_with_vietnamese_as_default()
    {
        Languages.Supported.Select(c => c.Name).ShouldBe(new[] { "vi", "en" });
        Languages.Default.Name.ShouldBe("vi");
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("")]
    [InlineData(null)]
    public void Unsupported_language_falls_back_to_vietnamese(string? code)
    {
        Languages.Resolve(code).Name.ShouldBe("vi");
    }

    [Theory]
    [InlineData("en")]
    [InlineData("EN")]
    public void Language_codes_are_case_insensitive(string code)
    {
        Languages.Resolve(code).Name.ShouldBe("en");
    }

    [Fact]
    public void Translations_follow_the_requested_language()
    {
        Translations.Get("Nav_Calendar", Languages.Resolve("en")).ShouldBe("Calendar");
        Translations.Get("Nav_Calendar", Languages.Resolve("vi")).ShouldBe(ResxFiles.ReadLanguage("vi")["Nav_Calendar"]);
    }

    [Fact]
    public void Missing_key_is_shown_in_brackets()
    {
        Translations.Get("Does_Not_Exist", Languages.Default).ShouldBe("[Does_Not_Exist]");
    }
}
