using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Diagnostics;

/// <summary>Facts about this run of the app, collected in Program.cs.</summary>
public sealed record AppEnvironment(string AppVersion, string OperatingSystem, bool IsAdministrator);

/// <summary>Diagnostics: is the app running as Administrator? Without it nothing can be changed.</summary>
public sealed class AppHealthCheck : IHealthCheck
{
    private readonly AppEnvironment _environment;

    public AppHealthCheck(AppEnvironment environment)
    {
        _environment = environment;
    }

    public string ModuleName => LogTags.Core;

    public Task<HealthResult> CheckAsync(CancellationToken ct = default)
    {
        string detail = $"NetSwitch {_environment.AppVersion}, {_environment.OperatingSystem}";
        return Task.FromResult(_environment.IsAdministrator
            ? new HealthResult(ModuleName, HealthStatus.Ok, "Berjalan sebagai Administrator.", detail)
            : new HealthResult(ModuleName, HealthStatus.Error,
                $"[{ErrorCodes.App.NotAdministrator}] Tidak berjalan sebagai Administrator, pengaturan jaringan tidak bisa diubah.", detail));
    }
}
