using NetSwitch.Common.Logging;
using NetSwitch.Core.Logging;

namespace NetSwitch.Common.Tests;

// IDisposable: xUnit calls Dispose() after each test → the temp folder is cleaned up.
public sealed class FileLoggerTests : IDisposable
{
    private readonly string _logDir = Path.Combine(Path.GetTempPath(), "NetSwitchTests", Guid.NewGuid().ToString("N"));
    private static readonly DateTime FixedNow = new(2026, 12, 9, 10, 15, 2, 123);

    public void Dispose()
    {
        if (Directory.Exists(_logDir))
        {
            Directory.Delete(_logDir, recursive: true);
        }
    }

    [Fact]
    public void FormatLine_UsesAgreedFormat()
    {
        string line = FileLogger.FormatLine(FixedNow, LogLevel.Info, "VLAN", "Set VlanID 69 OK");

        Assert.Equal("2026-12-09 10:15:02.123 [INFO ] [VLAN] Set VlanID 69 OK", line);
    }

    [Fact]
    public void Write_AppendsLineToDailyFile()
    {
        var logger = new FileLogger(_logDir, () => FixedNow);

        logger.Info(LogTags.Ping, "first");
        logger.Error(LogTags.Vlan, "second");

        string[] lines = File.ReadAllLines(Path.Combine(_logDir, "2026-12-09.log"));
        Assert.Equal(2, lines.Length);
        Assert.EndsWith("[INFO ] [PING] first", lines[0]);
        Assert.EndsWith("[ERROR] [VLAN] second", lines[1]);
    }

    [Fact]
    public void Write_RaisesLineWritten()
    {
        var logger = new FileLogger(_logDir, () => FixedNow);
        string? received = null;
        logger.LineWritten += line => received = line;

        logger.Warn(LogTags.Ui, "hello");

        Assert.NotNull(received);
        Assert.EndsWith("[WARN ] [UI] hello", received);
    }

    [Fact]
    public void Write_UnwritableFolder_DoesNotThrow()
    {
        // A file where the log folder should be → creating the folder fails.
        Directory.CreateDirectory(_logDir);
        string blocker = Path.Combine(_logDir, "blocker");
        File.WriteAllText(blocker, "");
        var logger = new FileLogger(Path.Combine(blocker, "logs"), () => FixedNow);

        var exception = Record.Exception(() => logger.Info(LogTags.Ui, "must not crash"));

        Assert.Null(exception);
    }

    [Fact]
    public void DeleteOldLogs_RemovesOnlyDatedLogsOlderThanKeepDays()
    {
        Directory.CreateDirectory(_logDir);
        string old = Path.Combine(_logDir, "2026-11-01.log");     // 38 days old → deleted
        string recent = Path.Combine(_logDir, "2026-11-20.log");  // 19 days old → kept
        string other = Path.Combine(_logDir, "notes.log");        // not a dated log → kept
        foreach (string file in new[] { old, recent, other })
        {
            File.WriteAllText(file, "x");
        }

        var logger = new FileLogger(_logDir, () => FixedNow);
        int deleted = logger.DeleteOldLogs(keepDays: 30);

        Assert.Equal(1, deleted);
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(recent));
        Assert.True(File.Exists(other));
    }
}
