using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Adapters;

/// <summary>Diagnostics: is at least one physical wired adapter detected?</summary>
public sealed class AdaptersHealthCheck : IHealthCheck
{
    private readonly IAdapterService _adapters;

    public AdaptersHealthCheck(IAdapterService adapters)
    {
        _adapters = adapters;
    }

    public string ModuleName => LogTags.Adapters;

    public async Task<HealthResult> CheckAsync(CancellationToken ct = default)
    {
        Result<IReadOnlyList<AdapterInfo>> result = await _adapters.GetAdaptersAsync(physicalOnly: true, ct).ConfigureAwait(false);
        if (!result.Ok)
        {
            return new HealthResult(ModuleName, HealthStatus.Error, result.Error!.ToString(), result.Error.Detail);
        }

        var wired = result.Value!.Where(a => !a.IsWireless).ToList();
        if (wired.Count == 0)
        {
            return new HealthResult(ModuleName, HealthStatus.Warning, "Tidak ada adapter LAN fisik yang terdeteksi.");
        }

        string list = string.Join("; ", wired.Select(a => $"{a.Alias} ({a.Description}) {a.Status}"));
        return new HealthResult(ModuleName, HealthStatus.Ok, $"{wired.Count} adapter LAN fisik terdeteksi.", list);
    }
}
