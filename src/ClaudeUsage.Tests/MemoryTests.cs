using ClaudeUsage.Services;
using ClaudeUsage.ViewModels;
using Xunit;

namespace ClaudeUsage.Tests;

public sealed class MemoryTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    // 100 GB of memory, so committed gigabytes are also percent.
    private static MemorySnapshot Committed(long gigabytes) =>
        new(100 * Gigabyte, 50 * Gigabyte, gigabytes * Gigabyte, 120 * Gigabyte);

    [Theory]
    [InlineData(89, MemoryLevel.Normal)]
    [InlineData(90, MemoryLevel.Warning)]
    [InlineData(99, MemoryLevel.Warning)]
    [InlineData(100, MemoryLevel.Critical)]
    [InlineData(115, MemoryLevel.Critical)]
    public void LevelFollowsCommittedShareOfTotal(long committed, MemoryLevel expected)
    {
        var memory = new MemoryViewModel();
        memory.Update(Committed(committed));
        Assert.Equal(expected, memory.Level);
    }

    [Fact]
    public void SmallMovesAroundAThresholdDoNotAlertAgain()
    {
        var memory = new MemoryViewModel();
        var changes = new List<MemoryLevel>();
        memory.LevelChanged += (_, now) => changes.Add(now);

        long[] values = [89, 90, 88, 91, 100, 98, 101, 96, 88, 86];
        for (var i = 0; i < values.Length; i++)
        {
            memory.Update(Committed(values[i]));
        }

        Assert.Equal(
            [MemoryLevel.Warning, MemoryLevel.Critical, MemoryLevel.Warning, MemoryLevel.Normal],
            changes);
    }

    [Fact]
    public void NoReadingKeepsTheLastValues()
    {
        var memory = new MemoryViewModel();
        memory.Update(null);
        Assert.False(memory.IsAvailable);

        memory.Update(Committed(115));
        memory.Update(null);
        Assert.True(memory.IsAvailable);
        Assert.Equal("115.0 of 100.0 GB (115%)", memory.CommittedText);
        Assert.Equal("50.0 of 100.0 GB (50%)", memory.InUseText);
    }

    [Fact]
    public void ParsesLinuxMemInfo()
    {
        const string text = "MemTotal:       1000 kB\nMemFree:  100 kB\nMemAvailable:    400 kB\nCommitLimit:  1500 kB\nCommitted_AS:    1200 kB\nHugePages_Total:       0\n";
        Assert.Equal(new MemorySnapshot(1000 * 1024, 600 * 1024, 1200 * 1024, 1500 * 1024), MemoryReader.ParseMemInfo(text));
        Assert.Null(MemoryReader.ParseMemInfo("MemTotal: 1000 kB\n"));
    }

    // On Windows this also checks the structure layout: total memory must be
    // the figure the .NET runtime gets on its own.
    [Fact]
    public void ReadsThisComputer()
    {
        var reading = MemoryReader.Read();
        if (OperatingSystem.IsMacOS())
        {
            Assert.Null(reading);
            return;
        }

        Assert.NotNull(reading);
        var memory = reading.Value;
        TestContext.Current.TestOutputHelper?.WriteLine(memory.ToString());
        Assert.InRange(memory.InUse, 1, memory.Total);
        Assert.True(memory.Committed > 0);
        Assert.True(memory.CommitLimit > 0);
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes, memory.Total);
            Assert.InRange(memory.Committed, 1, memory.CommitLimit);
        }
    }
}
