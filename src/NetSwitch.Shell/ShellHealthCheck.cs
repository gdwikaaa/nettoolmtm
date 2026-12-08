using System.Text.Json;
using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Shell;

/// <summary>
/// Diagnostics: can powershell.exe run, is it in FullLanguage mode (not restricted by company policy),
/// and are the network modules (NetTCPIP, NetAdapter, DnsClient) available?
/// </summary>
public sealed class ShellHealthCheck : IHealthCheck
{
    private const string Script = """
        $missing = @('NetTCPIP', 'NetAdapter', 'DnsClient') | Where-Object { -not (Get-Module -ListAvailable -Name $_) }
        [pscustomobject]@{
            Version      = $PSVersionTable.PSVersion.ToString()
            LanguageMode = [string]$ExecutionContext.SessionState.LanguageMode
            Missing      = @($missing)
        } | ConvertTo-Json -Compress
        """;

    private readonly IPowerShellRunner _runner;

    public ShellHealthCheck(IPowerShellRunner runner)
    {
        _runner = runner;
    }

    public string ModuleName => LogTags.Shell;

    public async Task<HealthResult> CheckAsync(CancellationToken ct = default)
    {
        Result<PowerShellResult> run = await _runner.RunAsync(Script, TimeSpan.FromSeconds(20), ct).ConfigureAwait(false);
        if (!run.Ok)
        {
            return new HealthResult(ModuleName, HealthStatus.Error, run.Error!.ToString(), run.Error.Detail);
        }

        ShellInfo? info;
        try
        {
            info = JsonSerializer.Deserialize<ShellInfo>(run.Value!.StdOut);
        }
        catch (JsonException ex)
        {
            return new HealthResult(ModuleName, HealthStatus.Error, "Output PowerShell tidak bisa dibaca.", ex.Message);
        }

        if (info is null)
        {
            return new HealthResult(ModuleName, HealthStatus.Error, "Output PowerShell kosong.");
        }

        if (info.LanguageMode != "FullLanguage")
        {
            return new HealthResult(ModuleName, HealthStatus.Error,
                $"PowerShell dibatasi kebijakan (LanguageMode={info.LanguageMode}). Perintah jaringan tidak bisa jalan.");
        }

        if (info.Missing.Count > 0)
        {
            return new HealthResult(ModuleName, HealthStatus.Error,
                $"Modul PowerShell tidak ada: {string.Join(", ", info.Missing)}.");
        }

        return new HealthResult(ModuleName, HealthStatus.Ok,
            $"PowerShell {info.Version} siap (FullLanguage, modul jaringan lengkap).");
    }

    // Shape of the JSON printed by Script. Property names must match.
    private sealed class ShellInfo
    {
        public string Version { get; set; } = "";
        public string LanguageMode { get; set; } = "";
        public List<string> Missing { get; set; } = [];
    }
}
