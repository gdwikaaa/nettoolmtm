using System.Text.Json;
using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Shell;

namespace NetSwitch.Vlan;

/// <summary>
/// Reads and changes the VLAN ID, which is a setting of the network DRIVER ("advanced property").
/// Changing it restarts the adapter, so SetVlanAsync only returns when the adapter is usable again.
/// </summary>
public sealed class VlanService : IVlanService
{
    public const int UpTimeoutSeconds = 15;

    private const string NotUpMarker = "NETSWITCH_ADAPTER_NOT_UP";

    // Limit for the whole script: driver restart (several seconds) + waiting for Up.
    private static readonly TimeSpan SetTimeout = TimeSpan.FromSeconds(UpTimeoutSeconds + 30);

    private readonly IPowerShellRunner _runner;
    private readonly IAppLogger _logger;

    public VlanService(IPowerShellRunner runner, IAppLogger logger)
    {
        _runner = runner;
        _logger = logger;
    }

    public async Task<Result<VlanCapability>> GetCapabilityAsync(string alias, CancellationToken ct = default)
    {
        Result<PowerShellResult> run = await _runner.RunAsync(BuildProbeScript(alias), ct: ct).ConfigureAwait(false);
        if (!run.Ok)
        {
            return Fail<VlanCapability>(alias, MapError(run.Error!, alias, ErrorCodes.Vlan.ReadFailed, "Membaca VLAN"));
        }

        List<DriverProperty>? properties;
        try
        {
            properties = JsonSerializer.Deserialize<List<DriverProperty>>(run.Value!.StdOut);
        }
        catch (JsonException ex)
        {
            return Fail<VlanCapability>(alias,
                new AppError(ErrorCodes.Vlan.ReadFailed, $"Data VLAN adapter '{alias}' tidak bisa dibaca.", ex.Message));
        }

        VlanCapability capability = VlanPropertyDetector.Detect(properties ?? []);
        _logger.Info(LogTags.Vlan, capability.IsSupported
            ? $"'{alias}' supports VLAN: {capability.RegistryKeyword}={capability.CurrentValue} (range {capability.MinValue}-{capability.MaxValue})"
            : $"'{alias}' has no VLAN ID setting in its driver");
        return Result<VlanCapability>.Success(capability);
    }

    public async Task<Result<bool>> SetVlanAsync(string alias, int vlanId, CancellationToken ct = default)
    {
        Result<VlanCapability> probe = await GetCapabilityAsync(alias, ct).ConfigureAwait(false);
        if (!probe.Ok)
        {
            return Result<bool>.Failure(probe.Error!);
        }

        VlanCapability capability = probe.Value!;
        if (!capability.IsSupported)
        {
            return Fail<bool>(alias, new AppError(ErrorCodes.Vlan.NotSupported, $"Driver adapter '{alias}' tidak mendukung VLAN."));
        }

        if (vlanId < capability.MinValue || vlanId > capability.MaxValue)
        {
            return Fail<bool>(alias, new AppError(ErrorCodes.Vlan.OutOfRange,
                $"VLAN ID {vlanId} di luar batas driver '{alias}' ({capability.MinValue}–{capability.MaxValue})."));
        }

        if (capability.CurrentValue == vlanId)
        {
            _logger.Info(LogTags.Vlan, $"'{alias}' already has VLAN {vlanId}, skipped (no adapter restart)");
            return Result<bool>.Success(true);
        }

        Result<PowerShellResult> run = await _runner
            .RunAsync(BuildSetScript(alias, capability.RegistryKeyword!, vlanId), SetTimeout, ct).ConfigureAwait(false);
        if (!run.Ok)
        {
            return Fail<bool>(alias, MapError(run.Error!, alias, ErrorCodes.Vlan.SetFailed, $"Set VLAN {vlanId}"));
        }

        _logger.Info(LogTags.Vlan,
            $"Set {capability.RegistryKeyword} {capability.CurrentValue} -> {vlanId} on '{alias}' OK ({run.Value!.Duration.TotalSeconds:0.0}s)");
        return Result<bool>.Success(true);
    }

    /// <summary>Lists all driver properties about VLAN as JSON; choosing the right one happens in C#.</summary>
    public static string BuildProbeScript(string alias) =>
        AdapterScript.Find(alias)
        + """
          $items = @(Get-NetAdapterAdvancedProperty -AllProperties |
              Where-Object { $_.Name -eq $adapter.Name -and ($_.RegistryKeyword -match 'vlan' -or $_.DisplayName -match 'vlan') } |
              ForEach-Object {
                  [pscustomobject]@{
                      Keyword     = [string]$_.RegistryKeyword
                      DisplayName = [string]$_.DisplayName
                      Value       = [string]($_.RegistryValue | Select-Object -First 1)
                      Min         = [string]$_.NumericParameterMinValue
                      Max         = [string]$_.NumericParameterMaxValue
                  }
              })
          ConvertTo-Json -InputObject $items -Compress
          """;

    /// <summary>
    /// Set → read back → wait. "Ready" = Status Up AND the IPv4 interface exists: while an adapter
    /// restarts Windows removes that interface for a while, and setting an IP then fails.
    /// Must be ready twice in a row, so a last "Up" from just before the restart is not trusted.
    /// </summary>
    public static string BuildSetScript(string alias, string keyword, int vlanId)
    {
        string findProperty =
            "Get-NetAdapterAdvancedProperty -AllProperties | Where-Object { $_.Name -eq $adapter.Name -and $_.RegistryKeyword -eq "
            + PowerShellEscape.Quote(keyword) + " }";

        return AdapterScript.Find(alias) + $$"""
            {{findProperty}} | Set-NetAdapterAdvancedProperty -RegistryValue '{{vlanId}}'
            $actual = [string](({{findProperty}}).RegistryValue | Select-Object -First 1)
            if ($actual -ne '{{vlanId}}') { throw "VLAN ID is '$actual' after setting it to '{{vlanId}}'." }

            $deadline = (Get-Date).AddSeconds({{UpTimeoutSeconds}})
            $readyCount = 0
            while ($readyCount -lt 2) {
                if ((Get-Date) -ge $deadline) { throw '{{NotUpMarker}}' }
                Start-Sleep -Milliseconds 500
                $now = Get-NetAdapter -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq $adapter.Name }
                if ($now -and $now.Status -eq 'Up' -and
                    (Get-NetIPInterface -InterfaceIndex $now.ifIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue)) {
                    $readyCount++
                } else {
                    $readyCount = 0
                }
            }
            """;
    }

    /// <summary>PS-003 becomes a VLAN/ADP code; timeout, cancel and start errors keep their PS-xxx code.</summary>
    private static AppError MapError(AppError error, string alias, string failCode, string action)
    {
        if (error.Code != ErrorCodes.Ps.CmdletError)
        {
            return error;
        }

        string detail = error.Detail ?? error.Message;
        if (detail.Contains(AdapterScript.NotFoundMarker, StringComparison.Ordinal))
        {
            return new AppError(ErrorCodes.Adp.NotFound, $"Adapter '{alias}' tidak ditemukan.");
        }

        if (detail.Contains(NotUpMarker, StringComparison.Ordinal))
        {
            return new AppError(ErrorCodes.Vlan.AdapterNotUp,
                $"VLAN sudah diganti, tetapi adapter '{alias}' belum terhubung setelah {UpTimeoutSeconds} detik. Cek kabel/port switch.");
        }

        return new AppError(failCode, $"{action} pada '{alias}' gagal: {detail.Trim().Split('\n')[0].Trim()}", detail);
    }

    private Result<T> Fail<T>(string alias, AppError error)
    {
        _logger.Error(LogTags.Vlan, $"'{alias}': {error}");
        return Result<T>.Failure(error);
    }
}
