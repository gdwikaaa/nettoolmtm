using NetSwitch.Common.Net;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Models;

namespace NetSwitch.Validation;

/// <summary>
/// Checks a template before save/apply. Pure logic: no network, no files.
/// Collects ALL problems (not just the first) so the editor can mark every wrong field at once.
/// </summary>
public sealed class TemplateValidator : ITemplateValidator
{
    public const int MinVlanId = 0;
    public const int MaxVlanId = 4094;

    public IReadOnlyList<ValidationError> Validate(NetworkTemplate template, IEnumerable<NetworkTemplate>? otherTemplates = null)
    {
        var errors = new List<ValidationError>();

        ValidateName(template, otherTemplates, errors);

        if (!template.UseDhcp)
        {
            ValidateStaticAddress(template, errors);
        }

        if (!template.DnsAuto)
        {
            ValidateDns(template, errors);
        }

        if (template.VlanId is < MinVlanId or > MaxVlanId)
        {
            Add(errors, nameof(NetworkTemplate.VlanId), ErrorCodes.Val.VlanOutOfRange,
                $"VLAN ID harus {MinVlanId}–{MaxVlanId} (0 = tanpa VLAN). Sekarang: {template.VlanId}.");
        }

        ValidatePingTargets(template, errors);

        return errors;
    }

    private static void ValidateName(NetworkTemplate template, IEnumerable<NetworkTemplate>? others, List<ValidationError> errors)
    {
        if (string.IsNullOrWhiteSpace(template.Name))
        {
            Add(errors, nameof(NetworkTemplate.Name), ErrorCodes.Val.NameEmpty, "Nama template wajib diisi.");
            return;
        }

        string name = template.Name.Trim();
        bool isDuplicate = others is not null && others.Any(other =>
            other.Id != template.Id
            && string.Equals(other.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase));

        if (isDuplicate)
        {
            Add(errors, nameof(NetworkTemplate.Name), ErrorCodes.Val.NameDuplicate,
                $"Nama template '{name}' sudah dipakai template lain.");
        }
    }

    private static void ValidateStaticAddress(NetworkTemplate template, List<ValidationError> errors)
    {
        int prefix = template.PrefixLength;
        bool prefixOk = prefix is >= 1 and <= 32;
        if (!prefixOk)
        {
            Add(errors, nameof(NetworkTemplate.PrefixLength), ErrorCodes.Val.PrefixOutOfRange,
                $"Prefix harus 1–32 (mis. 24 = 255.255.255.0). Sekarang: {prefix}.");
        }

        // ip stays null when the IP is missing/invalid; later checks then skip what needs it.
        uint? ip = null;
        string ipText = template.IpAddress?.Trim() ?? "";

        if (ipText.Length == 0)
        {
            Add(errors, nameof(NetworkTemplate.IpAddress), ErrorCodes.Val.IpInvalid,
                "IP address wajib diisi untuk mode static.");
        }
        else if (!IpHelper.TryParseIPv4(ipText, out uint parsedIp))
        {
            Add(errors, nameof(NetworkTemplate.IpAddress), ErrorCodes.Val.IpInvalid,
                $"IP address '{ipText}' tidak valid (contoh benar: 192.168.1.10).");
        }
        else if (!IpHelper.IsUsableHost(parsedIp))
        {
            Add(errors, nameof(NetworkTemplate.IpAddress), ErrorCodes.Val.IpReserved,
                $"IP address '{ipText}' adalah alamat khusus (0.x, 127.x, atau ≥ 224.x) dan tidak bisa dipakai.");
        }
        else
        {
            ip = parsedIp;
            if (prefixOk && IpHelper.IsNetworkOrBroadcast(parsedIp, prefix))
            {
                Add(errors, nameof(NetworkTemplate.IpAddress), ErrorCodes.Val.IpNetworkOrBroadcast,
                    $"IP address '{ipText}' adalah alamat network/broadcast untuk /{prefix}.");
            }
        }

        ValidateGateway(template, ip, prefixOk, errors);
    }

    private static void ValidateGateway(NetworkTemplate template, uint? ip, bool prefixOk, List<ValidationError> errors)
    {
        string gatewayText = template.Gateway?.Trim() ?? "";
        if (gatewayText.Length == 0)
        {
            return; // No gateway is allowed (e.g. direct link to a Ruijie device).
        }

        const string field = nameof(NetworkTemplate.Gateway);
        int prefix = template.PrefixLength;

        if (!IpHelper.TryParseIPv4(gatewayText, out uint gateway) || !IpHelper.IsUsableHost(gateway))
        {
            Add(errors, field, ErrorCodes.Val.GatewayInvalid, $"Gateway '{gatewayText}' tidak valid.");
            return;
        }

        if (ip is null || !prefixOk)
        {
            return; // Cannot compare with an invalid IP or prefix; those errors are already reported.
        }

        if (gateway == ip)
        {
            Add(errors, field, ErrorCodes.Val.GatewayEqualsIp, "Gateway tidak boleh sama dengan IP address.");
        }
        else if (!IpHelper.IsSameSubnet(gateway, ip.Value, prefix))
        {
            Add(errors, field, ErrorCodes.Val.GatewayOtherSubnet,
                $"Gateway '{gatewayText}' tidak satu subnet dengan {IpHelper.ToIPv4String(ip.Value)}/{prefix}.");
        }
        else if (IpHelper.IsNetworkOrBroadcast(gateway, prefix))
        {
            Add(errors, field, ErrorCodes.Val.GatewayInvalid,
                $"Gateway '{gatewayText}' adalah alamat network/broadcast untuk /{prefix}.");
        }
    }

    private static void ValidateDns(NetworkTemplate template, List<ValidationError> errors)
    {
        string dns1 = template.Dns1?.Trim() ?? "";
        string dns2 = template.Dns2?.Trim() ?? "";

        if (dns1.Length > 0 && !IsValidDnsServer(dns1))
        {
            Add(errors, nameof(NetworkTemplate.Dns1), ErrorCodes.Val.Dns1Invalid, $"DNS 1 '{dns1}' tidak valid.");
        }

        if (dns2.Length > 0 && dns1.Length == 0)
        {
            Add(errors, nameof(NetworkTemplate.Dns2), ErrorCodes.Val.Dns2WithoutDns1,
                "DNS 2 diisi tetapi DNS 1 kosong. Isi DNS 1 terlebih dahulu.");
        }
        else if (dns2.Length > 0 && !IsValidDnsServer(dns2))
        {
            Add(errors, nameof(NetworkTemplate.Dns2), ErrorCodes.Val.Dns2Invalid, $"DNS 2 '{dns2}' tidak valid.");
        }
    }

    /// <summary>Valid IPv4, not 0.x and not multicast. 127.x is allowed (local DNS resolver).</summary>
    private static bool IsValidDnsServer(string text) =>
        IpHelper.TryParseIPv4(text, out uint address) && (address >> 24) is > 0 and < 224;

    private static void ValidatePingTargets(NetworkTemplate template, List<ValidationError> errors)
    {
        foreach (string target in template.PingTargets)
        {
            string host = target?.Trim() ?? "";
            if (!IpHelper.IsValidHost(host))
            {
                Add(errors, nameof(NetworkTemplate.PingTargets), ErrorCodes.Val.PingTargetInvalid,
                    $"Ping target '{host}' bukan IP atau hostname yang valid.");
            }
        }
    }

    private static void Add(List<ValidationError> errors, string field, string code, string message) =>
        errors.Add(new ValidationError(field, new AppError(code, message)));
}
