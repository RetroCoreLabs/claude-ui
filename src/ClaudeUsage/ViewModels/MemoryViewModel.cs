using System.Globalization;
using Avalonia.Media;
using ClaudeUsage.Services;

namespace ClaudeUsage.ViewModels;

// Ordered from good to bad, so levels can be compared.
public enum MemoryLevel
{
    Normal,

    // Committed memory is close to the total memory of the computer.
    Warning,

    // Committed memory is at or above the total memory of the computer.
    Critical,
}

// The values of the memory card and the memory alert popup.
public sealed class MemoryViewModel : ViewModelBase
{
    // Committed memory as a percent of total memory.
    private const double WarningPercent = 90;
    private const double CriticalPercent = 100;

    // A level is only left when the value is more than this far below its
    // threshold, so a value that moves around a threshold does not alert again
    // and again.
    private const double ReleaseMargin = 3;

    private const double Gigabyte = 1024d * 1024 * 1024;

    private static readonly IBrush Blue = new SolidColorBrush(Color.Parse("#6C8CFF"));
    private static readonly IBrush Green = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IBrush Amber = new SolidColorBrush(Color.Parse("#FBBF24"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#F87171"));
    private static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#9AA3C0"));

    private MemorySnapshot _snapshot;

    // Raised after the level has changed, with the old and the new level.
    public event Action<MemoryLevel, MemoryLevel>? LevelChanged;

    // False until the first reading, and always on systems without one.
    public bool IsAvailable { get; private set; }

    public MemoryLevel Level { get; private set; }

    public double InUsePercent => PercentOfTotal(_snapshot.InUse);
    public string InUseText => AmountText(_snapshot.InUse);
    public IBrush InUseBrush => Blue;

    // Can be above 100; the bar then shows full.
    public double CommittedPercent => PercentOfTotal(_snapshot.Committed);
    public string CommittedText => AmountText(_snapshot.Committed);
    public IBrush CommittedBrush => Level switch
    {
        MemoryLevel.Critical => Red,
        MemoryLevel.Warning => Amber,
        _ => Green,
    };

    public string AlertText => Level switch
    {
        MemoryLevel.Critical => "Committed memory is above total memory",
        MemoryLevel.Warning => "Committed memory is close to total memory",
        _ => "",
    };

    public string LimitText => $"Commit limit {Gigabytes(_snapshot.CommitLimit)} GB";

    // Right side of the card's title line: the alert, or the limit when all is well.
    public string DetailText => Level == MemoryLevel.Normal ? LimitText : AlertText;
    public IBrush DetailBrush => Level == MemoryLevel.Normal ? Muted : CommittedBrush;

    // Without a reading (null) the last values stay.
    public void Update(MemorySnapshot? reading)
    {
        if (reading is not { Total: > 0 } snapshot)
        {
            return;
        }

        _snapshot = snapshot;
        var before = Level;
        Level = NextLevel(before, CommittedPercent);

        if (!IsAvailable)
        {
            IsAvailable = true;
            Raise(nameof(IsAvailable));
        }

        Raise(nameof(InUsePercent));
        Raise(nameof(InUseText));
        Raise(nameof(CommittedPercent));
        Raise(nameof(CommittedText));
        Raise(nameof(LimitText));
        Raise(nameof(DetailText));

        if (Level != before)
        {
            Raise(nameof(Level));
            Raise(nameof(CommittedBrush));
            Raise(nameof(AlertText));
            Raise(nameof(DetailBrush));
            LevelChanged?.Invoke(before, Level);
        }
    }

    private static MemoryLevel NextLevel(MemoryLevel current, double percent)
    {
        var critical = current == MemoryLevel.Critical ? CriticalPercent - ReleaseMargin : CriticalPercent;
        if (percent >= critical)
        {
            return MemoryLevel.Critical;
        }

        var warning = current >= MemoryLevel.Warning ? WarningPercent - ReleaseMargin : WarningPercent;
        return percent >= warning ? MemoryLevel.Warning : MemoryLevel.Normal;
    }

    private double PercentOfTotal(long bytes) => _snapshot.Total > 0 ? 100d * bytes / _snapshot.Total : 0;

    private string AmountText(long bytes) =>
        string.Create(CultureInfo.InvariantCulture, $"{Gigabytes(bytes)} of {Gigabytes(_snapshot.Total)} GB ({PercentOfTotal(bytes):0}%)");

    private static string Gigabytes(long bytes) => (bytes / Gigabyte).ToString("0.0", CultureInfo.InvariantCulture);
}
