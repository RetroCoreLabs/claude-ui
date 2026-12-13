using System.Globalization;
using System.Runtime.InteropServices;

namespace ClaudeUsage.Services;

// Memory of the whole computer at one moment, in bytes.
// InUse: physical memory that is not available to programs.
// Committed: memory the system has promised to programs, whether it lies in
// physical memory or in the page file.
// CommitLimit: the most the system says it can promise right now.
public readonly record struct MemorySnapshot(long Total, long InUse, long Committed, long CommitLimit);

public static class MemoryReader
{
    // Null when there is no reading: on macOS, which this does not support,
    // or when the call or the file failed.
    public static MemorySnapshot? Read()
    {
        if (OperatingSystem.IsWindows())
        {
            return ReadWindows();
        }

        if (!OperatingSystem.IsLinux())
        {
            return null;
        }

        try
        {
            return ParseMemInfo(File.ReadAllText("/proc/meminfo"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Reads the text of Linux /proc/meminfo, with lines such as
    // "MemTotal:       16384 kB". Null when one of the values is missing.
    internal static MemorySnapshot? ParseMemInfo(string text)
    {
        long? total = null, available = null, committed = null, limit = null;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            var colon = line.IndexOf(':');
            if (colon < 0)
            {
                continue;
            }

            var value = line[(colon + 1)..].Trim();
            var space = value.IndexOf(' ');
            if (space >= 0)
            {
                value = value[..space];
            }

            if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var kilobytes))
            {
                continue;
            }

            switch (line[..colon])
            {
                case "MemTotal": total = kilobytes * 1024; break;
                case "MemAvailable": available = kilobytes * 1024; break;
                case "Committed_AS": committed = kilobytes * 1024; break;
                case "CommitLimit": limit = kilobytes * 1024; break;
            }
        }

        return total is { } t and > 0 && available is { } a && committed is { } c && limit is { } l
            ? new MemorySnapshot(t, t - a, c, l)
            : null;
    }

    private static MemorySnapshot? ReadWindows()
    {
        if (!GetPerformanceInfo(out var info, Marshal.SizeOf<PerformanceInformation>()))
        {
            return null;
        }

        // The counts are in pages.
        long page = info.PageSize;
        return new MemorySnapshot(
            info.PhysicalTotal * page,
            (info.PhysicalTotal - info.PhysicalAvailable) * page,
            info.CommitTotal * page,
            info.CommitLimit * page);
    }

    // PERFORMANCE_INFORMATION in psapi.h; the SIZE_T fields are pointer sized.
    [StructLayout(LayoutKind.Sequential)]
    private struct PerformanceInformation
    {
        public int Size;
        public nint CommitTotal;
        public nint CommitLimit;
        public nint CommitPeak;
        public nint PhysicalTotal;
        public nint PhysicalAvailable;
        public nint SystemCache;
        public nint KernelTotal;
        public nint KernelPaged;
        public nint KernelNonpaged;
        public nint PageSize;
        public int HandleCount;
        public int ProcessCount;
        public int ThreadCount;
    }

    [DllImport("psapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPerformanceInfo(out PerformanceInformation info, int size);
}
