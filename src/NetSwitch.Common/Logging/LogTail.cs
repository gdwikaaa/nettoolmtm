using System.Text;
using System.Text.RegularExpressions;

namespace NetSwitch.Common.Logging;

/// <summary>
/// Reads the last log entries for the diagnostics report. One entry can have many lines (a PowerShell
/// script); scripts that succeeded are shortened, so the interesting entries stay visible.
/// </summary>
public static class LogTail
{
    private static readonly Regex EntryStart = new(@"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3} \[");

    public static IReadOnlyList<string> Read(string logDirectory, int maxEntries = 50)
    {
        try
        {
            if (!Directory.Exists(logDirectory))
            {
                return [];
            }

            // yyyy-MM-dd names sort by date. Two files: just after midnight today's file is almost empty.
            IEnumerable<string> files = Directory.GetFiles(logDirectory, "????-??-??.log").Order(StringComparer.Ordinal).TakeLast(2);
            List<string> entries = SplitEntries(files.SelectMany(ReadLines));
            int skip = Math.Max(0, entries.Count - maxEntries);
            return Enumerable.Range(skip, entries.Count - skip).Select(i => Shorten(entries, i)).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [$"(log tidak bisa dibaca: {ex.Message})"];
        }
    }

    private static List<string> ReadLines(string path)
    {
        // FileShare.ReadWrite: the logger may be writing to this file right now.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            lines.Add(line);
        }
        return lines;
    }

    private static List<string> SplitEntries(IEnumerable<string> lines)
    {
        var entries = new List<string>();
        foreach (string line in lines)
        {
            if (entries.Count == 0 || EntryStart.IsMatch(line))
            {
                entries.Add(line);
            }
            else
            {
                entries[^1] += Environment.NewLine + line; // continuation of the previous entry
            }
        }
        return entries;
    }

    /// <summary>Keeps the full script only when one of the next PowerShell results is an error (two scripts can overlap).</summary>
    private static string Shorten(List<string> entries, int index)
    {
        string entry = entries[index];
        if (!entry.Contains("] [PS] Run ", StringComparison.Ordinal))
        {
            return entry;
        }

        bool failed = entries.Skip(index + 1)
            .Where(e => e.Contains("] [PS] ", StringComparison.Ordinal))
            .Take(3)
            .Any(e => e.Contains("[ERROR]", StringComparison.Ordinal));
        string[] lines = entry.Split(Environment.NewLine);
        return failed || lines.Length == 1 ? entry : $"{lines[0]} ({lines.Length - 1} baris script)";
    }
}
