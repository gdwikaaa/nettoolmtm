using System.Security.Principal;
using NetSwitch.App.Forms;
using NetSwitch.Common;
using NetSwitch.Common.Logging;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Logging;

namespace NetSwitch.App;

internal static class Program
{
    /// <summary>
    /// Entry point. This is the ONLY place that wires implementations
    /// (file logger, PowerShell services, repositories, ...) to Core interfaces.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        // Applies HighDpiMode, visual styles and default font from the .csproj settings.
        ApplicationConfiguration.Initialize();

        AppPaths paths = AppPaths.CreateDefault();
        var logger = new FileLogger(paths.LogsDirectory);
        int deletedLogs = logger.DeleteOldLogs(keepDays: 30);

        bool isAdministrator = IsRunningAsAdministrator();
        logger.Info(LogTags.Ui,
            $"NetSwitch {typeof(Program).Assembly.GetName().Version} started. " +
            $"Admin={isAdministrator}, OS={Environment.OSVersion.VersionString}, " +
            $"DataDir='{paths.DataDirectory}' (portable={paths.IsPortable}), old logs deleted={deletedLogs}");

        if (!isAdministrator)
        {
            logger.Warn(LogTags.Ui, $"[{ErrorCodes.App.NotAdministrator}] Not running as Administrator.");
        }

        RegisterCrashLogging(logger);

        Application.Run(new MainForm(isAdministrator, paths.DataDirectory));

        logger.Info(LogTags.Ui, "NetSwitch closed.");
    }

    /// <summary>Unexpected exceptions are written to the log instead of disappearing.</summary>
    private static void RegisterCrashLogging(FileLogger logger)
    {
        // Exceptions on the UI thread (e.g. inside a button click): log + tell the user, app keeps running.
        Application.ThreadException += (_, e) =>
        {
            logger.Error(LogTags.Ui, $"Unhandled UI exception: {e.Exception}");
            MessageBox.Show(
                $"Terjadi error tak terduga. Detail sudah dicatat di log:\n{logger.CurrentLogFilePath}",
                "NetSwitch", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };

        // Exceptions on other threads: the app will close, but at least it is logged.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            logger.Error(LogTags.Ui, $"Unhandled exception (fatal): {e.ExceptionObject}");
    }

    private static bool IsRunningAsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
