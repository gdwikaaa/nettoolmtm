using System.Text;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Diagnostics;

/// <summary>
/// Runs the health checks of all modules at the same time and builds the report text.
/// Read-only for the network. A check that crashes becomes an error row; the others still run.
/// </summary>
public sealed class DiagnosticsService : IDiagnosticsService
{
    private readonly IReadOnlyList<IHealthCheck> _checks;
    private readonly AppEnvironment _environment;
    private readonly Func<IReadOnlyList<string>> _readLogTail;
    private readonly IAppLogger _logger;

    /// <param name="readLogTail">Returns the last log entries.</param>
    public DiagnosticsService(
        IEnumerable<IHealthCheck> checks, AppEnvironment environment, Func<IReadOnlyList<string>> readLogTail, IAppLogger logger)
    {
        _checks = checks.ToList();
        _environment = environment;
        _readLogTail = readLogTail;
        _logger = logger;
    }

    public async Task<DiagnosticsReport> RunAsync(CancellationToken ct = default)
    {
        // Before the checks: they write many log lines themselves and would push the real problem out of the report.
        IReadOnlyList<string> logTail = _readLogTail();
        _logger.Info(LogTags.Diagnostics, $"Running {_checks.Count} health checks");

        // Task.WhenAll keeps the order of the checks, whichever finishes first.
        HealthResult[] results = await Task.WhenAll(_checks.Select(check => RunOneAsync(check, ct))).ConfigureAwait(false);

        foreach (HealthResult result in results.Where(r => r.Status != HealthStatus.Ok))
        {
            _logger.Warn(LogTags.Diagnostics, $"{result.ModuleName} {result.Status}: {result.Message}");
        }
        _logger.Info(LogTags.Diagnostics, Summary(results));

        return new DiagnosticsReport(results, BuildText(results, logTail));
    }

    private async Task<HealthResult> RunOneAsync(IHealthCheck check, CancellationToken ct)
    {
        try
        {
            return await check.CheckAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) // any exception: diagnostics must also work when a module is broken
        {
            _logger.Error(LogTags.Diagnostics, $"Health check {check.ModuleName} crashed: {ex}");
            return new HealthResult(check.ModuleName, HealthStatus.Error, $"Pengecekan gagal: {ex.Message}", ex.GetType().Name);
        }
    }

    private static string Summary(IReadOnlyList<HealthResult> results) =>
        $"{results.Count(r => r.Status == HealthStatus.Ok)} OK, " +
        $"{results.Count(r => r.Status == HealthStatus.Warning)} peringatan, " +
        $"{results.Count(r => r.Status == HealthStatus.Error)} error";

    private string BuildText(IReadOnlyList<HealthResult> results, IReadOnlyList<string> logTail)
    {
        var text = new StringBuilder();
        text.AppendLine("=== NetSwitch: laporan diagnostik ===");
        text.AppendLine($"Waktu   : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        text.AppendLine($"Versi   : NetSwitch {_environment.AppVersion}, {_environment.OperatingSystem}");
        text.AppendLine($"Hasil   : {Summary(results)}");
        text.AppendLine();

        foreach (HealthResult result in results)
        {
            string icon = result.Status switch
            {
                HealthStatus.Ok => "✅",
                HealthStatus.Warning => "⚠️",
                _ => "❌",
            };
            text.AppendLine($"{icon} [{result.ModuleName}] {result.Message}");
            if (!string.IsNullOrWhiteSpace(result.Detail))
            {
                text.AppendLine("     " + result.Detail.Trim().ReplaceLineEndings(Environment.NewLine + "     "));
            }
        }

        text.AppendLine();
        text.AppendLine($"=== {logTail.Count} entri log terakhir sebelum pengecekan ===");
        foreach (string entry in logTail)
        {
            text.AppendLine(entry);
        }
        return text.ToString();
    }
}
