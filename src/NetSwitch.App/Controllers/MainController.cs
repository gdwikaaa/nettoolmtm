using NetSwitch.Adapters;
using NetSwitch.Common.Net;
using NetSwitch.Common.Settings;
using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Controllers;

/// <summary>What MainForm needs to show after loading adapters.</summary>
public sealed record AdapterListState(IReadOnlyList<AdapterInfo> Adapters, AdapterInfo? Selected, string? ErrorMessage);

/// <summary>
/// Logic behind MainForm: loading adapters, remembering the selection, and turning
/// AdapterInfo into display text. No WinForms controls here → easy to test and debug.
/// </summary>
public sealed class MainController
{
    private readonly IAdapterService _adapterService;
    private readonly IVlanService _vlanService;
    private readonly SettingsStore _settingsStore;
    private readonly IAppLogger _logger;
    private AppSettings _settings;

    public MainController(IAdapterService adapterService, IVlanService vlanService, SettingsStore settingsStore, IAppLogger logger)
    {
        _adapterService = adapterService;
        _vlanService = vlanService;
        _settingsStore = settingsStore;
        _logger = logger;
        _settings = settingsStore.Load();
    }

    public bool ShowAllAdapters => _settings.ShowAllAdapters;

    public async Task<AdapterListState> LoadAdaptersAsync(bool showAll, CancellationToken ct = default)
    {
        if (showAll != _settings.ShowAllAdapters)
        {
            SaveSettings(_settings with { ShowAllAdapters = showAll });
        }

        Result<IReadOnlyList<AdapterInfo>> result = await _adapterService.GetAdaptersAsync(physicalOnly: !showAll, ct);
        if (!result.Ok)
        {
            return new AdapterListState([], null, result.Error!.ToString());
        }

        IReadOnlyList<AdapterInfo> adapters = result.Value!;
        AdapterInfo? selected = AdapterSelector.PickDefault(adapters, _settings.LastAdapterAlias);
        if (selected is null)
        {
            return new AdapterListState(adapters, null, "Tidak ada adapter jaringan yang terdeteksi.");
        }

        return new AdapterListState(adapters, selected, null);
    }

    /// <summary>Called when the user picks another adapter: remember it for next start on this machine.</summary>
    public void OnAdapterSelected(AdapterInfo adapter)
    {
        if (string.Equals(adapter.Alias, _settings.LastAdapterAlias, StringComparison.Ordinal))
        {
            return;
        }

        _logger.Info(LogTags.Ui, $"Adapter selected: '{adapter.Alias}'");
        SaveSettings(_settings with { LastAdapterAlias = adapter.Alias });
    }

    /// <summary>VLAN badge, e.g. "VLAN ✓ 888 (RegVlanid)". Separate from loading adapters so the list appears first.</summary>
    public async Task<string> GetVlanTextAsync(AdapterInfo adapter, CancellationToken ct = default) =>
        FormatVlan(await _vlanService.GetCapabilityAsync(adapter.Alias, ct));

    /// <summary>The Ping window starts with the gateway of the selected adapter (most common check).</summary>
    public static string? DefaultPingHost(AdapterInfo? adapter) => adapter?.Gateway;

    // ---------- display text ----------

    public static string FormatListItem(AdapterInfo adapter)
    {
        string kind = adapter.IsWireless ? " · Wi-Fi" : adapter.IsPhysical ? "" : " · virtual";
        return $"{adapter.Alias} ({adapter.Description}){kind}";
    }

    public static string FormatStatus(AdapterStatus status) => status switch
    {
        AdapterStatus.Up => "● Terhubung",
        AdapterStatus.Disconnected => "● Kabel tidak terhubung",
        AdapterStatus.Disabled => "● Nonaktif",
        _ => "● Tidak diketahui",
    };

    /// <summary>e.g. "192.168.1.10/24 (255.255.255.0) · GW 192.168.1.1 · DNS 8.8.8.8, 1.1.1.1 (otomatis) · DHCP"</summary>
    public static string FormatConfig(AdapterInfo adapter)
    {
        string ip = adapter.IpAddress is null
            ? "Tidak ada IP"
            : $"{adapter.IpAddress}/{adapter.PrefixLength} ({SafeMask(adapter.PrefixLength)})";

        string gateway = adapter.Gateway is null ? "Tanpa gateway" : $"GW {adapter.Gateway}";

        string dns = adapter.DnsServers.Count == 0 ? "DNS —" : $"DNS {string.Join(", ", adapter.DnsServers)}";
        if (adapter.IsDnsAutomatic && adapter.DnsServers.Count > 0)
        {
            dns += " (otomatis)";
        }

        string mode = adapter.IsDhcp ? "DHCP" : "Static";

        return $"{ip}  ·  {gateway}  ·  {dns}  ·  {mode}";
    }

    public static string FormatVlan(Result<VlanCapability> result)
    {
        if (!result.Ok)
        {
            return $"VLAN ? {result.Error}";
        }

        VlanCapability vlan = result.Value!;
        if (!vlan.IsSupported)
        {
            return "VLAN ✗ (tidak didukung driver)";
        }

        string value = vlan.CurrentValue switch
        {
            null => "?",
            0 => "0 = tanpa tag",
            int id => id.ToString(),
        };
        return $"VLAN ✓ {value} ({vlan.RegistryKeyword})";
    }

    public static string FormatDetails(AdapterInfo adapter, string vlanText)
    {
        string speed = adapter.LinkSpeed is null ? "" : $"  ·  {adapter.LinkSpeed}";
        return $"MAC {adapter.MacAddress}{speed}  ·  {vlanText}";
    }

    private static string SafeMask(int prefix) => prefix is >= 0 and <= 32 ? IpHelper.PrefixToMask(prefix) : "?";

    private void SaveSettings(AppSettings updated)
    {
        _settings = updated;
        _settingsStore.Save(updated);
    }
}
