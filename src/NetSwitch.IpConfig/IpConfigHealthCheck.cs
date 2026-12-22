using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Shell;

namespace NetSwitch.IpConfig;

/// <summary>Diagnostics (read-only): do the cmdlets we need exist, and is the Windows DHCP Client service running?</summary>
public sealed class IpConfigHealthCheck : IHealthCheck
{
    // Prints the missing cmdlets, or DHCP_STOPPED, or nothing when all is fine.
    private const string Script = """
        $needed = 'Set-NetIPInterface', 'New-NetIPAddress', 'Remove-NetIPAddress', 'Remove-NetRoute', 'Set-DnsClientServerAddress'
        $missing = @($needed | Where-Object { -not (Get-Command $_ -ErrorAction SilentlyContinue) })
        if ($missing.Count -gt 0) { $missing -join ', ' }
        elseif ((Get-Service -Name Dhcp).Status -ne 'Running') { 'DHCP_STOPPED' }
        """;

    private readonly IPowerShellRunner _runner;

    public IpConfigHealthCheck(IPowerShellRunner runner)
    {
        _runner = runner;
    }

    public string ModuleName => LogTags.IpConfig;

    public async Task<HealthResult> CheckAsync(CancellationToken ct = default)
    {
        Result<PowerShellResult> run = await _runner.RunAsync(Script, ct: ct).ConfigureAwait(false);
        if (!run.Ok)
        {
            return new HealthResult(ModuleName, HealthStatus.Error, run.Error!.ToString(), run.Error.Detail);
        }

        return run.Value!.StdOut.Trim() switch
        {
            "" => new HealthResult(ModuleName, HealthStatus.Ok, "Perintah pengubah IP/DNS tersedia."),
            "DHCP_STOPPED" => new HealthResult(ModuleName, HealthStatus.Warning,
                "Service Windows 'DHCP Client' tidak berjalan — mode DHCP tidak akan mendapat IP."),
            string missing => new HealthResult(ModuleName, HealthStatus.Error, $"Cmdlet tidak ada: {missing}."),
        };
    }
}
