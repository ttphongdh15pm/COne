using Bunit;
using COne.Localization;
using COne.Web.Components.Layout;
using COne.Web.Localization;
using Microsoft.Extensions.DependencyInjection;
using Radzen;

namespace COne.Web.Tests;

public sealed class NavMenuTests : IDisposable
{
    private readonly BunitContext _context = new();

    public NavMenuTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddRadzenComponents();
        _context.Services.AddScoped<Translator>();
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public void Menu_lists_every_section_in_english()
    {
        using var culture = new TestCulture("en");

        var menu = _context.Render<NavMenu>();

        foreach (var title in new[] { "Feed", "Communities", "Calendar", "Documents", "Saved", "Settings" })
        {
            menu.Markup.ShouldContain(title);
        }
    }

    [Fact]
    public void Menu_is_translated_to_vietnamese()
    {
        using var culture = new TestCulture("vi");

        var menu = _context.Render<NavMenu>();

        menu.Markup.ShouldContain(Translations.Get("Nav_Calendar", Languages.Resolve("vi")));
        menu.Markup.ShouldNotContain(">Calendar<");
    }

    [Fact]
    public void Every_menu_entry_has_a_translation()
    {
        foreach (var item in NavigationItems.All)
        {
            Translations.Get(item.Key, Languages.Resolve("en")).ShouldNotStartWith("[");
        }
    }
}
