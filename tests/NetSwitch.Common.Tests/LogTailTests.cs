using NetSwitch.Common.Logging;
using NetSwitch.Core.Logging;

namespace NetSwitch.Common.Tests;

public sealed class LogTailTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"netswitch-tail-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private FileLogger Logger(int day = 2) => new(_directory, () => new DateTime(2026, 1, day, 10, 0, 0));

    [Fact]
    public void MissingFolder_IsEmpty() => Assert.Empty(LogTail.Read(_directory));

    [Fact]
    public void ReturnsLastEntries_AcrossMidnight()
    {
        Logger(day: 1).Info("UI", "yesterday");
        Logger(day: 2).Info("UI", "one");
        Logger(day: 2).Info("UI", "two");

        Assert.Equal(["yesterday", "one", "two"], LogTail.Read(_directory).Select(e => e.Split("[UI] ")[1]));
        Assert.EndsWith("two", Assert.Single(LogTail.Read(_directory, maxEntries: 1)));
    }

    [Fact]
    public void Script_IsShortened_UnlessItFailed()
    {
        FileLogger logger = Logger();
        logger.Info("PS", $"Run (timeout 30s):{Environment.NewLine}good-1{Environment.NewLine}good-2");
        logger.Info("PS", "OK in 1s");
        logger.Info("PS", "OK in 1s");
        logger.Info("PS", "OK in 1s");
        logger.Info("PS", $"Run (timeout 30s):{Environment.NewLine}bad-1");
        logger.Error("PS", "[PS-003] Exit 1");

        IReadOnlyList<string> entries = LogTail.Read(_directory);

        Assert.Equal(6, entries.Count);
        Assert.EndsWith("(2 baris script)", entries[0]);
        Assert.Contains("bad-1", entries[4]);
    }

    [Fact]
    public void FileInUse_CanStillBeRead()
    {
        Logger().Info("UI", "x");
        using var writer = new FileStream(Path.Combine(_directory, "2026-01-02.log"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite);

        Assert.EndsWith("x", Assert.Single(LogTail.Read(_directory)));
    }
}
