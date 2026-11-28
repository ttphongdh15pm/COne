using System.Globalization;
using Avalonia.Headless.XUnit;
using COne.Desktop.Localization;
using COne.Localization;

namespace COne.Desktop.Tests;

/// <summary>
/// Runtime language switching in the desktop app. Translation file checks live in COne.Localization.Tests.
/// Every test runs on the Avalonia UI thread: switching language updates bound controls, which must happen on that thread.
/// </summary>
public sealed class LocalizationTests
{
    private static string Vietnamese(string key) => Translations.Get(key, Languages.Resolve("vi"));

    [AvaloniaFact]
    public void Switching_language_changes_the_text()
    {
        var localizer = Localizer.Instance;

        localizer.SetCulture("en");
        localizer["Nav_Calendar"].ShouldBe("Calendar");

        localizer.SetCulture("vi");
        localizer["Nav_Calendar"].ShouldBe(Vietnamese("Nav_Calendar"));
        localizer["Nav_Calendar"].ShouldNotBe("Calendar");
    }

    [AvaloniaFact]
    public void Live_text_updates_when_the_language_changes()
    {
        var localizer = Localizer.Instance;
        localizer.SetCulture("en");
        var text = localizer.Text("Nav_Documents");
        text.Value.ShouldBe("Documents");

        localizer.SetCulture("vi");

        text.Value.ShouldBe(Vietnamese("Nav_Documents"));
    }

    [AvaloniaFact]
    public void Switching_language_raises_culture_changed_once()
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

    [AvaloniaFact]
    public void Dates_follow_the_ui_language()
    {
        Localizer.Instance.SetCulture("en");
        CultureInfo.CurrentCulture.Name.ShouldBe("en");

        Localizer.Instance.SetCulture("vi");
        CultureInfo.CurrentCulture.Name.ShouldBe("vi");
    }
}
