using NetSwitch.Core.Models;

namespace NetSwitch.Orchestration;

/// <summary>Compares what was requested with what Windows reports afterwards. Pure logic.</summary>
public static class ConfigComparer
{
    /// <summary>Returns the differences (empty = everything matches).</summary>
    public static IReadOnlyList<string> Differences(NetworkTemplate wanted, AdapterInfo actual)
    {
        var differences = new List<string>();

        void Compare(string field, string expected, string found)
        {
            if (!string.Equals(expected, found, StringComparison.OrdinalIgnoreCase))
            {
                differences.Add($"{field}: seharusnya {expected}, terbaca {found}");
            }
        }

        Compare("Mode", wanted.UseDhcp ? "DHCP" : "static", actual.IsDhcp ? "DHCP" : "static");
        if (!wanted.UseDhcp)
        {
            Compare("IP", $"{wanted.IpAddress}/{wanted.PrefixLength}", $"{actual.IpAddress ?? "-"}/{actual.PrefixLength}");

            // Without a link Windows hides the route, although it is saved.
            if (actual.Status == AdapterStatus.Up)
            {
                Compare("Gateway", TextOrDash(wanted.Gateway), TextOrDash(actual.Gateway));
            }
        }

        string[] dns = RequestedDns(wanted);
        Compare("DNS",
            dns.Length == 0 ? "otomatis" : string.Join(", ", dns),
            actual.IsDnsAutomatic ? "otomatis" : string.Join(", ", actual.DnsServers.Distinct()));

        // Null = the driver has no VLAN setting, which is the same as "no tag".
        Compare("VLAN", wanted.VlanId.ToString(), (actual.VlanId ?? 0).ToString());
        return differences;
    }

    /// <summary>Empty = automatic.</summary>
    public static string[] RequestedDns(NetworkTemplate template) => template.DnsAuto
        ? []
        : new[] { template.Dns1, template.Dns2 }.Where(d => !string.IsNullOrWhiteSpace(d)).OfType<string>().Distinct().ToArray();

    private static string TextOrDash(string? text) => string.IsNullOrWhiteSpace(text) ? "-" : text;
}
