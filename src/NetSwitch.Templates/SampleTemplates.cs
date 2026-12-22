using NetSwitch.Core.Models;

namespace NetSwitch.Templates;

/// <summary>Examples written on first start, so the list is not empty and shows what is possible.</summary>
internal static class SampleTemplates
{
    public static IReadOnlyList<NetworkTemplate> Create() =>
    [
        new()
        {
            Name = "Kantor - LAN", Group = "Kantor", IpAddress = "192.168.1.101", Gateway = "192.168.1.1",
            Dns1 = "8.8.8.8", Dns2 = "1.1.1.1", SortOrder = 1,
        },
        new()
        {
            Name = "VLAN 1069", Group = "Kantor", IpAddress = "192.168.69.100", Gateway = "192.168.69.1",
            Dns1 = "8.8.8.8", Dns2 = "1.1.1.1", VlanId = 1069, SortOrder = 2,
        },
        new()
        {
            Name = "Ruijie default", Group = "Ruijie", Description = "Akses langsung ke perangkat, tanpa gateway.",
            IpAddress = "10.44.77.201", DnsAuto = true, PingTargets = ["10.44.77.200"], SortOrder = 3,
        },
    ];
}
