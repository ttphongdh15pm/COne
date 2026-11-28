using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(COne.Desktop.Tests.TestAppBuilder))]

// Localizer is a process-wide singleton; tests that switch language must not run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace COne.Desktop.Tests;

/// <summary>Runs the real App with the headless platform: no screen needed, works in CI.</summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
