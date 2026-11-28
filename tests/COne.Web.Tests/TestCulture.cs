using System.Globalization;
using COne.Localization;

namespace COne.Web.Tests;

/// <summary>Sets the UI culture for one test and restores it afterwards.</summary>
internal sealed class TestCulture : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

    public TestCulture(string code)
    {
        var culture = Languages.Resolve(code);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
    }
}
