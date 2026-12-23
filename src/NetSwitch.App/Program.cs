using System.Runtime.InteropServices;
using System.Security.Principal;
using NetSwitch.Adapters;
using NetSwitch.App.Controllers;
using NetSwitch.App.Forms;
using NetSwitch.Common;
using NetSwitch.Common.Health;
using NetSwitch.Common.Logging;
using NetSwitch.Common.Settings;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Diagnostics;
using NetSwitch.IpConfig;
using NetSwitch.Orchestration;
using NetSwitch.Ping;
using NetSwitch.Shell;
using NetSwitch.Snapshot;
using NetSwitch.Templates;
using NetSwitch.Validation;
using NetSwitch.Vlan;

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

        // ---------- composition: connect implementations to interfaces ----------
        var powerShell = new PowerShellRunner(logger);
        IAdapterService adapterService = new AdapterService(powerShell, logger);
        var settingsStore = new SettingsStore(paths.SettingsFile, logger);
        IVlanService vlanService = new VlanService(powerShell, logger);
        var mainController = new MainController(adapterService, vlanService, settingsStore, logger);
        IPingService pingService = new PingService(logger);
        ITemplateValidator validator = new TemplateValidator();
        // Cmdlets first; netsh only when Windows rejects the cmdlets.
        IIpConfigService ipConfigService = new FallbackIpConfigService(
            new IpConfigService(powerShell, logger), new NetshIpConfigService(powerShell, logger), logger);

        // Local function: every Ping window gets its own controller, so several hosts can be pinged at once.
        void OpenPingWindow(string? host) => new PingForm(new PingController(pingService, logger), host).Show();

        void OpenIpTestDialog(IWin32Window owner, AdapterInfo adapter)
        {
            using var form = new IpTestForm(new IpTestController(ipConfigService, vlanService, validator, logger, adapter));
            form.ShowDialog(owner);
        }

        ITemplateRepository templateRepository = new TemplateRepository(paths.TemplatesFile, logger);
        var templatePanel = new TemplatePanel(new TemplateController(templateRepository, validator, logger));

        ISnapshotService snapshotService = new SnapshotService(paths.SnapshotsDirectory, logger);
        IApplyOrchestrator orchestrator = new ApplyOrchestrator(
            validator, adapterService, vlanService, ipConfigService, snapshotService, pingService, logger);
        var applyController = new ApplyController(orchestrator, snapshotService);

        var environment = new AppEnvironment(
            typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "?", RuntimeInformation.OSDescription, isAdministrator);
        IDiagnosticsService diagnostics = new DiagnosticsService(
            [
                new AppHealthCheck(environment),
                new LogHealthCheck(paths),
                new ShellHealthCheck(powerShell),
                new AdaptersHealthCheck(adapterService),
                new IpConfigHealthCheck(powerShell),
                new VlanHealthCheck(adapterService, vlanService),
                new ValidationHealthCheck(validator),
                new TemplatesHealthCheck(templateRepository, validator),
                new SnapshotHealthCheck(paths.SnapshotsDirectory),
                new PingHealthCheck(pingService),
            ],
            environment, () => LogTail.Read(paths.LogsDirectory), logger);

        void OpenDiagnostics(IWin32Window owner)
        {
            using var form = new DiagnosticsForm(new DiagnosticsController(diagnostics));
            form.ShowDialog(owner);
        }

        Application.Run(new MainForm(
            mainController, applyController, templatePanel, logger, isAdministrator, paths.DataDirectory, OpenPingWindow, OpenIpTestDialog, OpenDiagnostics));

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
