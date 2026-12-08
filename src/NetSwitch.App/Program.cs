using System.Security.Principal;
using NetSwitch.App.Forms;

namespace NetSwitch.App;

internal static class Program
{
    /// <summary>
    /// Entry point. Later milestones: this is the ONLY place that wires
    /// implementations (PowerShell services, file repositories, ...) to Core interfaces.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        // Applies HighDpiMode, visual styles and default font from the .csproj settings.
        ApplicationConfiguration.Initialize();

        Application.Run(new MainForm(isAdministrator: IsRunningAsAdministrator()));
    }

    private static bool IsRunningAsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
