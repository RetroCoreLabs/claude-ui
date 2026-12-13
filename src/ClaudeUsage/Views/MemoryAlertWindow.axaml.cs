using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ClaudeUsage.Views;

// Popup in the bottom right corner of the main screen. It stays on top until
// it is dismissed or memory is back to normal, and does not take the keyboard
// away from the program in use.
public partial class MemoryAlertWindow : Window
{
    private const int ScreenMargin = 16;

    public MemoryAlertWindow()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        if (Screens.Primary is not { } screen)
        {
            return;
        }

        // Positions are in pixels, window sizes in scaled units.
        var size = PixelSize.FromSize(FrameSize ?? ClientSize, screen.Scaling);
        Position = new PixelPoint(
            screen.WorkingArea.Right - size.Width - ScreenMargin,
            screen.WorkingArea.Bottom - size.Height - ScreenMargin);
    }

    private void OnDismissClick(object? sender, RoutedEventArgs e) => Close();
}
