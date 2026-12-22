using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Vlan;

/// <summary>Diagnostics (read-only): which wired adapters support a VLAN ID, and through which keyword?</summary>
public sealed class VlanHealthCheck : IHealthCheck
{
    private readonly IAdapterService _adapters;
    private readonly IVlanService _vlan;

    public VlanHealthCheck(IAdapterService adapters, IVlanService vlan)
    {
        _adapters = adapters;
        _vlan = vlan;
    }

    public string ModuleName => LogTags.Vlan;

    public async Task<HealthResult> CheckAsync(CancellationToken ct = default)
    {
        Result<IReadOnlyList<AdapterInfo>> adapters = await _adapters.GetAdaptersAsync(physicalOnly: true, ct).ConfigureAwait(false);
        if (!adapters.Ok)
        {
            return new HealthResult(ModuleName, HealthStatus.Error, adapters.Error!.ToString(), adapters.Error.Detail);
        }

        var lines = new List<string>();
        int supported = 0;
        AppError? error = null;
        foreach (AdapterInfo adapter in adapters.Value!.Where(a => !a.IsWireless))
        {
            Result<VlanCapability> result = await _vlan.GetCapabilityAsync(adapter.Alias, ct).ConfigureAwait(false);
            if (!result.Ok)
            {
                error ??= result.Error;
                lines.Add($"{adapter.Alias}: {result.Error}");
            }
            else if (result.Value!.IsSupported)
            {
                supported++;
                lines.Add($"{adapter.Alias}: ✓ {result.Value.RegistryKeyword} = {result.Value.CurrentValue}");
            }
            else
            {
                lines.Add($"{adapter.Alias}: ✗ tidak didukung driver");
            }
        }

        string detail = string.Join("; ", lines);
        if (error is not null)
        {
            return new HealthResult(ModuleName, HealthStatus.Error, error.ToString(), detail);
        }

        return supported > 0
            ? new HealthResult(ModuleName, HealthStatus.Ok, $"{supported} adapter mendukung VLAN.", detail)
            : new HealthResult(ModuleName, HealthStatus.Warning, "Tidak ada adapter LAN yang mendukung VLAN.", detail);
    }
}
