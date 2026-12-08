namespace NetSwitch.Core.Logging;

public enum LogLevel
{
    Debug,
    Info,
    Warn,
    Error,
}

/// <summary>
/// Logging abstraction. Every module logs with its own tag (see <see cref="LogTags"/>)
/// so the log file can be filtered per module when troubleshooting.
/// </summary>
public interface IAppLogger
{
    void Write(LogLevel level, string tag, string message);
}

/// <summary>Shortcuts: logger.Info("VLAN", "...") instead of logger.Write(LogLevel.Info, "VLAN", "...").</summary>
public static class AppLoggerExtensions
{
    public static void Debug(this IAppLogger logger, string tag, string message) => logger.Write(LogLevel.Debug, tag, message);
    public static void Info(this IAppLogger logger, string tag, string message) => logger.Write(LogLevel.Info, tag, message);
    public static void Warn(this IAppLogger logger, string tag, string message) => logger.Write(LogLevel.Warn, tag, message);
    public static void Error(this IAppLogger logger, string tag, string message) => logger.Write(LogLevel.Error, tag, message);
}

/// <summary>Logger that ignores everything. Handy in unit tests.</summary>
public sealed class NullAppLogger : IAppLogger
{
    public static NullAppLogger Instance { get; } = new();

    public void Write(LogLevel level, string tag, string message)
    {
    }
}
