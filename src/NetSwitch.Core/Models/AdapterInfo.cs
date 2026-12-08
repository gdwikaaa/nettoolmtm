namespace NetSwitch.Core.Models;

public enum AdapterStatus
{
    Unknown,
    Up,
    Disconnected,
    Disabled,
}

/// <summary>
/// A network adapter and its current IPv4 configuration.
/// Also used as the snapshot content (to roll back to).
/// </summary>
public sealed record AdapterInfo
{
    public string Alias { get; init; } = "";          // e.g. "Ethernet 2"
    public string Description { get; init; } = "";    // e.g. "Realtek PCIe GbE Family Controller"
    public int InterfaceIndex { get; init; }
    public string MacAddress { get; init; } = "";
    public AdapterStatus Status { get; init; }
    public bool IsPhysical { get; init; }
    public bool IsWireless { get; init; }
    public string? LinkSpeed { get; init; }

    public bool IsDhcp { get; init; }
    public string? IpAddress { get; init; }
    public int PrefixLength { get; init; }
    public string? Gateway { get; init; }
    public bool IsDnsAutomatic { get; init; }
    public IReadOnlyList<string> DnsServers { get; init; } = [];

    /// <summary>Current VLAN ID; null when the driver has no VLAN setting.</summary>
    public int? VlanId { get; init; }
}
