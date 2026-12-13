using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using ClaudeUsage.Models;
using ClaudeUsage.Services;
using ClaudeUsage.ViewModels;
using ClaudeUsage.Views;
using Xunit;

namespace ClaudeUsage.Tests;

// The view model is given its settings and never started, and no setting is
// changed through it, so the user's own settings file is not written and
// nothing is fetched.
public sealed class WindowTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    [Fact]
    public void SettingsFileFromAnOlderVersionStaysOnTheTaskbarAndAlerts()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"refreshSeconds":300,"layout":"horizontal"}""")!;
        Assert.False(settings.HideToTrayOnMinimise);
        Assert.True(settings.MemoryAlert);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task MinimisedWindowHidesOnlyWhenChosen(bool hideToTray) => OnUiThread(() =>
    {
        var window = new MainWindow
        {
            DataContext = new MainWindowViewModel(new AppSettings { HideToTrayOnMinimise = hideToTray }),
        };
        window.Show();
        window.WindowState = WindowState.Minimized;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(!(hideToTray && OperatingSystem.IsWindows()), window.IsVisible);
        window.Close();
    });

    // Set CLAUDE_USAGE_TEST_PICTURES to a folder to save the drawn windows there.
    [Theory]
    [InlineData(AppSettings.LayoutVertical, 60, false)]
    [InlineData(AppSettings.LayoutHorizontal, 105, false)]
    [InlineData(AppSettings.LayoutVertical, 93, true)]
    public Task WindowsDraw(string layout, long committed, bool settingsOpen) => OnUiThread(() =>
    {
        var viewModel = new MainWindowViewModel(new AppSettings { Layout = layout }) { IsSettingsOpen = settingsOpen };
        string[] kinds = ["session", "weekly_all", "weekly_scoped"];
        for (var i = 0; i < kinds.Length; i++)
        {
            var entry = JsonSerializer.Deserialize<LimitEntry>($$"""{"kind":"{{kinds[i]}}","group":"weekly","percent":40,"severity":"normal"}""")!;
            viewModel.Limits.Add(new LimitCardViewModel(entry, DateTimeOffset.Now, true, null));
        }

        viewModel.Memory.Update(new MemorySnapshot(100 * Gigabyte, 50 * Gigabyte, committed * Gigabyte, 120 * Gigabyte));
        Draw(new MainWindow { DataContext = viewModel }, $"main-{layout}-{committed}");
        Draw(new MemoryAlertWindow { DataContext = viewModel.Memory }, $"alert-{committed}");
    });

    // Draws docs/screenshot.png and docs/memory-alert.png of the README, with
    // sample values. Saved to the same folder as the pictures above.
    [Fact]
    public Task ReadmePictures() => OnUiThread(() =>
    {
        var now = DateTimeOffset.Now;
        var viewModel = new MainWindowViewModel(new AppSettings { DisplayMode = AppSettings.DisplayUsed });
        LimitEntry[] entries =
        [
            new() { Kind = "session", Group = "session", Percent = 24, Severity = "normal", ResetsAt = now.AddMinutes(192.5) },
            new() { Kind = "weekly_all", Group = "weekly", Percent = 58, Severity = "normal", ResetsAt = now.AddMinutes(4152.5) },
            new()
            {
                Kind = "weekly_scoped",
                Group = "weekly",
                Percent = 91,
                Severity = "critical",
                ResetsAt = now.AddMinutes(4152.5),
                Scope = new LimitScope { Model = new ScopeModel { DisplayName = "Fable" } },
            },
        ];
        for (var i = 0; i < entries.Length; i++)
        {
            viewModel.Limits.Add(new LimitCardViewModel(entries[i], now, true, null));
        }

        viewModel.StatusText = $"Updated {now:HH:mm:ss}";
        viewModel.Memory.Update(new MemorySnapshot(64 * Gigabyte, 37 * Gigabyte, 45 * Gigabyte, 80 * Gigabyte));
        Draw(new MainWindow { DataContext = viewModel }, "screenshot");

        viewModel.Memory.Update(new MemorySnapshot(64 * Gigabyte, 52 * Gigabyte, 67 * Gigabyte, 80 * Gigabyte));
        Draw(new MemoryAlertWindow { DataContext = viewModel.Memory }, "memory-alert");
    });

    private static Task OnUiThread(Action test) =>
        HeadlessUnitTestSession.GetOrStartForAssembly(typeof(WindowTests).Assembly)
            .Dispatch(test, TestContext.Current.CancellationToken);

    private static void Draw(Window window, string name)
    {
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("CLAUDE_USAGE_TEST_PICTURES") is { Length: > 0 } folder)
        {
            frame.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
        }

        window.Close();
    }
}
