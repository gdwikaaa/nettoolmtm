using NetSwitch.Common;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Snapshot;

/// <summary>Diagnostics: can the snapshot folder be written? Without it, apply is refused.</summary>
public sealed class SnapshotHealthCheck : IHealthCheck
{
    private readonly string _directory;

    public SnapshotHealthCheck(string directory)
    {
        _directory = directory;
    }

    public string ModuleName => LogTags.Snapshot;

    public Task<HealthResult> CheckAsync(CancellationToken ct = default) =>
        Task.FromResult(AppPaths.CanWriteTo(_directory)
            ? new HealthResult(ModuleName, HealthStatus.Ok, "Folder snapshot bisa ditulis.", _directory)
            : new HealthResult(ModuleName, HealthStatus.Error, "Folder snapshot tidak bisa ditulis.", _directory));
}
