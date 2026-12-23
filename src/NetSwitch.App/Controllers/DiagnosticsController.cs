using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Controllers;

/// <summary>Logic behind DiagnosticsForm: run the checks, remember the last report, display text.</summary>
public sealed class DiagnosticsController
{
    private static readonly Dictionary<string, string> ModuleTitles = new()
    {
        [LogTags.Core] = "Aplikasi",
        [LogTags.Log] = "Log",
        [LogTags.Validation] = "Validasi",
        [LogTags.Shell] = "PowerShell",
        [LogTags.Adapters] = "Adapter",
        [LogTags.IpConfig] = "IP & DNS",
        [LogTags.Vlan] = "VLAN",
        [LogTags.Templates] = "Template",
        [LogTags.Snapshot] = "Snapshot",
        [LogTags.Ping] = "Ping",
    };

    private readonly IDiagnosticsService _diagnostics;

    public DiagnosticsController(IDiagnosticsService diagnostics)
    {
        _diagnostics = diagnostics;
    }

    /// <summary>Null until the first run finished.</summary>
    public DiagnosticsReport? LastReport { get; private set; }

    public async Task<DiagnosticsReport> RunAsync(CancellationToken ct) => LastReport = await _diagnostics.RunAsync(ct);

    public static string FormatModule(HealthResult result) =>
        ModuleTitles.TryGetValue(result.ModuleName, out string? title) ? $"{title} ({result.ModuleName})" : result.ModuleName;

    public static string FormatStatus(HealthStatus status) => status switch
    {
        HealthStatus.Ok => "✓ OK",
        HealthStatus.Warning => "! Perhatian",
        _ => "✗ Error",
    };

    public static string FormatSummary(DiagnosticsReport report)
    {
        int errors = report.Results.Count(r => r.Status == HealthStatus.Error);
        int warnings = report.Results.Count(r => r.Status == HealthStatus.Warning);
        return errors + warnings == 0
            ? $"Semua {report.Results.Count} modul sehat."
            : $"{errors} error, {warnings} peringatan dari {report.Results.Count} modul. Klik barisnya untuk melihat detail.";
    }
}
