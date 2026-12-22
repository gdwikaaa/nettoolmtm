using NetSwitch.Core.Models;

namespace NetSwitch.Orchestration;

/// <summary>Turns a snapshot into a temporary template, so rollback uses the same steps as a normal apply.</summary>
public static class SnapshotTemplate
{
    public static NetworkTemplate From(AdapterInfo snapshot) => new()
    {
        Name = "Rollback",
        UseDhcp = snapshot.IsDhcp,
        IpAddress = snapshot.IsDhcp ? null : snapshot.IpAddress,
        PrefixLength = snapshot.IsDhcp ? 24 : snapshot.PrefixLength,
        Gateway = snapshot.IsDhcp ? null : snapshot.Gateway,
        DnsAuto = snapshot.IsDnsAutomatic,
        Dns1 = snapshot.IsDnsAutomatic ? null : snapshot.DnsServers.ElementAtOrDefault(0),
        Dns2 = snapshot.IsDnsAutomatic ? null : snapshot.DnsServers.ElementAtOrDefault(1),
        VlanId = snapshot.VlanId ?? 0,
    };
}
