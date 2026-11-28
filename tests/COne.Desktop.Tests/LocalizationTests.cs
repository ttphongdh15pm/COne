using COne.Desktop.Localization;

namespace COne.Desktop.Tests;

public sealed class LocalizationTests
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
    public void Every_supported_culture_has_a_translation_file_or_is_the_neutral_language()
    {
        foreach (var culture in Localizer.SupportedCultures.Where(c => c.Name != "en"))
        {
            File.Exists(Path.Combine(ResxFiles.Directory, $"Strings.{culture.Name}.resx")).ShouldBeTrue(culture.Name);
        }
    }

    [Fact]
    public void Mvp_supports_vietnamese_and_english_with_vietnamese_as_default()
    {
        Localizer.SupportedCultures.Select(c => c.Name).ShouldBe(new[] { "vi", "en" });
        Localizer.DefaultCulture.Name.ShouldBe("vi");
    }

    [Fact]
    public void Switching_language_changes_the_text()
    {
        var localizer = Localizer.Instance;

        localizer.SetCulture("en");
        localizer["Nav_Calendar"].ShouldBe("Calendar");

        localizer.SetCulture("vi");
        localizer["Nav_Calendar"].ShouldBe(ResxFiles.ReadLanguage("vi")["Nav_Calendar"]);
        localizer["Nav_Calendar"].ShouldNotBe("Calendar");
    }

    [Fact]
    public void Switching_language_raises_culture_changed()
    {
        var localizer = Localizer.Instance;
        localizer.SetCulture("en");
        var raised = 0;
        void Handler(object? sender, EventArgs e) => raised++;
        localizer.CultureChanged += Handler;

        try
        {
            localizer.SetCulture("vi");
            localizer.SetCulture("vi");
        }
        finally
        {
            localizer.CultureChanged -= Handler;
        }

        raised.ShouldBe(1);
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("")]
    [InlineData(null)]
    public void Unsupported_language_falls_back_to_vietnamese(string? code)
    {
        Localizer.Resolve(code).Name.ShouldBe("vi");
    }

    [Fact]
    public void Missing_key_is_shown_in_brackets()
    {
        Localizer.Instance["Does_Not_Exist"].ShouldBe("[Does_Not_Exist]");
    }

    [Fact]
    public void Dates_follow_the_ui_language()
    {
        Localizer.Instance.SetCulture("en");
        System.Globalization.CultureInfo.CurrentCulture.Name.ShouldBe("en");

        Localizer.Instance.SetCulture("vi");
        System.Globalization.CultureInfo.CurrentCulture.Name.ShouldBe("vi");
    }
}
