using Avalonia;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using ClaudeUsage.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace ClaudeUsage.Tests;

// An application without the real App's tray icon and network fetch. Windows
// are drawn in memory; nothing is shown on the screen.
public sealed class TestApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new FluentTheme());
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
