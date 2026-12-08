using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Common.Health;

/// <summary>Diagnostics: can the log folder be written, and where is the data folder?</summary>
public sealed class LogHealthCheck : IHealthCheck
{
    private readonly AppPaths _paths;

    public LogHealthCheck(AppPaths paths)
    {
        _paths = paths;
    }

    public string ModuleName => LogTags.Log;

    public Task<HealthResult> CheckAsync(CancellationToken ct = default)
    {
        string location = _paths.IsPortable ? "portable (di sebelah .exe)" : "%APPDATA% (fallback)";

        HealthResult result = AppPaths.CanWriteTo(_paths.LogsDirectory)
            ? new HealthResult(ModuleName, HealthStatus.Ok,
                $"Folder log bisa ditulis. Data: {location}", _paths.LogsDirectory)
            : new HealthResult(ModuleName, HealthStatus.Error,
                "Folder log tidak bisa ditulis.", _paths.LogsDirectory);

        // Nothing to await here, so wrap the value in a completed Task.
        return Task.FromResult(result);
    }
}
