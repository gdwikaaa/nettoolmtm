using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.App.Controllers;

/// <summary>Result of a button in the IP test window: success or not, plus the text to show.</summary>
public sealed record IpTestOutcome(bool Ok, string Message);

/// <summary>
/// Logic behind IpTestForm (M4/M5): validate the input, then call the IP or VLAN service for one adapter.
/// Input is carried in a NetworkTemplate, so the normal template validator can be reused.
/// </summary>
public sealed class IpTestController
{
    private readonly IIpConfigService _ipConfig;
    private readonly IVlanService _vlan;
    private readonly ITemplateValidator _validator;
    private readonly IAppLogger _logger;

    public IpTestController(IIpConfigService ipConfig, IVlanService vlan, ITemplateValidator validator, IAppLogger logger, AdapterInfo adapter)
    {
        _ipConfig = ipConfig;
        _vlan = vlan;
        _validator = validator;
        _logger = logger;
        Adapter = adapter;
    }

    public AdapterInfo Adapter { get; }

    public Task<IpTestOutcome> SetStaticAsync(NetworkTemplate input) =>
        RunAsync(
            input with { DnsAuto = true }, // this button does not use the DNS fields → do not validate them
            () => _ipConfig.SetStaticAsync(Adapter.Alias, input.IpAddress!, input.PrefixLength, input.Gateway),
            $"IP {input.IpAddress}/{input.PrefixLength} terpasang.");

    public Task<IpTestOutcome> SetDnsAsync(NetworkTemplate input) =>
        RunAsync(
            input with { UseDhcp = true }, // skips the IP/gateway checks
            () => _ipConfig.SetDnsAsync(Adapter.Alias, input.Dns1, input.Dns2),
            string.IsNullOrEmpty(input.Dns1) ? "DNS dikembalikan ke otomatis." : "DNS terpasang.");

    public Task<IpTestOutcome> SetDhcpAsync() =>
        RunAsync(
            new NetworkTemplate { UseDhcp = true, DnsAuto = true },
            ResetToDhcpAsync,
            "Mode DHCP aktif, VLAN 0 (tanpa tag). IP baru bisa butuh beberapa detik — klik Refresh di jendela utama.");

    /// <summary>VLAN first: changing it restarts the adapter, and DHCP must ask for an IP on the untagged network.</summary>
    private async Task<Result<bool>> ResetToDhcpAsync()
    {
        Result<bool> vlan = await _vlan.SetVlanAsync(Adapter.Alias, 0);

        // A driver without VLAN support never has a tag, so there is nothing to reset.
        if (!vlan.Ok && vlan.Error!.Code != ErrorCodes.Vlan.NotSupported)
        {
            return Result<bool>.Failure(vlan.Error with { Message = vlan.Error.Message + " DHCP belum diaktifkan." });
        }

        return await _ipConfig.SetDhcpAsync(Adapter.Alias);
    }

    public Task<Result<VlanCapability>> GetVlanAsync() => _vlan.GetCapabilityAsync(Adapter.Alias);

    public Task<IpTestOutcome> SetVlanAsync(int vlanId) =>
        RunAsync(
            new NetworkTemplate { UseDhcp = true, DnsAuto = true, VlanId = vlanId },
            () => _vlan.SetVlanAsync(Adapter.Alias, vlanId),
            vlanId == 0 ? "VLAN dilepas (0 = tanpa tag), adapter terhubung lagi." : $"VLAN {vlanId} terpasang, adapter terhubung lagi.");

    private async Task<IpTestOutcome> RunAsync(NetworkTemplate toValidate, Func<Task<Result<bool>>> action, string successMessage)
    {
        IReadOnlyList<ValidationError> errors = _validator.Validate(toValidate with { Name = "uji" });
        if (errors.Count > 0)
        {
            return new IpTestOutcome(false, string.Join(Environment.NewLine, errors.Select(e => e.Error.ToString())));
        }

        // This test window takes no snapshot (APPLY does): at least the old configuration can be found in the log.
        _logger.Info(LogTags.Ui, $"IP test on '{Adapter.Alias}'. Config when the window opened: {MainController.FormatConfig(Adapter)}");

        Result<bool> result = await action();
        return result.Ok ? new IpTestOutcome(true, successMessage) : new IpTestOutcome(false, result.Error!.ToString());
    }
}
