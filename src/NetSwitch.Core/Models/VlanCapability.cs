namespace NetSwitch.Core.Models;

/// <summary>
/// Result of probing an adapter's driver for VLAN support.
/// The registry keyword differs per driver (e.g. "VlanID" or "RegVlanid"),
/// so it is detected per adapter instead of hardcoded.
/// </summary>
public sealed record VlanCapability
{
    public bool IsSupported { get; init; }
    public string? RegistryKeyword { get; init; }
    public int MinValue { get; init; }
    public int MaxValue { get; init; }
    public int? CurrentValue { get; init; }

    public static VlanCapability NotSupported { get; } = new() { IsSupported = false };
}
