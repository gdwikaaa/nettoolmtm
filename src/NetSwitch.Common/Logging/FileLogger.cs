using System.Globalization;
using System.Text;
using NetSwitch.Core.Logging;

namespace NetSwitch.Common.Logging;

/// <summary>
/// Writes one log file per day: &lt;logs&gt;\yyyy-MM-dd.log
/// Line format: 2026-12-09 10:15:02.123 [INFO ] [VLAN] Set VlanID 69 on 'Ethernet' OK (3.2s)
/// Logging never throws: a broken log must not crash the app.
/// </summary>
public sealed class FileLogger : IAppLogger
{
    private const string DateFormat = "yyyy-MM-dd";
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly string _logDirectory;
    private readonly Func<DateTime> _clock;
    private readonly object _writeLock = new();

    /// <param name="logDirectory">Folder for the .log files (created when needed).</param>
    /// <param name="clock">Current time source; tests pass a fixed time. Default: DateTime.Now.</param>
    public FileLogger(string logDirectory, Func<DateTime>? clock = null)
    {
        _logDirectory = logDirectory;
        _clock = clock ?? (() => DateTime.Now);
    }

    /// <summary>Raised after every line; the UI log panel will subscribe to this.</summary>
    public event Action<string>? LineWritten;

    public string LogDirectory => _logDirectory;

    public string CurrentLogFilePath => GetLogFilePath(_clock());

    public void Write(LogLevel level, string tag, string message)
    {
        DateTime now = _clock();
        string line = FormatLine(now, level, tag, message);

        // lock: only one thread appends at a time (ping and apply can log in parallel).
        lock (_writeLock)
        {
            try
            {
                Directory.CreateDirectory(_logDirectory);
                File.AppendAllText(GetLogFilePath(now), line + Environment.NewLine, Utf8NoBom);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Swallowed on purpose. The Diagnostics LOG check reports an unwritable folder.
            }
        }

        LineWritten?.Invoke(line);
    }

    public static string FormatLine(DateTime time, LogLevel level, string tag, string message)
    {
        string levelText = level switch
        {
            LogLevel.Debug => "DEBUG",
            LogLevel.Info => "INFO ",
            LogLevel.Warn => "WARN ",
            LogLevel.Error => "ERROR",
            _ => "?????",
        };

        return $"{time.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)} [{levelText}] [{tag}] {message}";
    }

    /// <summary>Deletes yyyy-MM-dd.log files older than keepDays. Returns how many were deleted.</summary>
    public int DeleteOldLogs(int keepDays = 30)
    {
        if (!Directory.Exists(_logDirectory))
        {
            return 0;
        }

        DateTime cutoff = _clock().Date.AddDays(-keepDays);
        int deleted = 0;

        foreach (string file in Directory.EnumerateFiles(_logDirectory, "*.log"))
        {
            bool isDatedLog = DateTime.TryParseExact(
                Path.GetFileNameWithoutExtension(file), DateFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime fileDate);

            if (!isDatedLog || fileDate >= cutoff)
            {
                continue;
            }

            try
            {
                File.Delete(file);
                deleted++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // File in use or read-only: try again next start.
            }
        }

        return deleted;
    }

    private string GetLogFilePath(DateTime time) =>
        Path.Combine(_logDirectory, time.ToString(DateFormat, CultureInfo.InvariantCulture) + ".log");
}
