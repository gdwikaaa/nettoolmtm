using NetSwitch.Core.Models;

namespace NetSwitch.Vlan;

/// <summary>One advanced property of a network driver, as read by PowerShell.</summary>
public sealed record DriverProperty(string? Keyword, string? DisplayName, string? Value, string? Min, string? Max);

/// <summary>
/// Finds the driver property that holds the VLAN ID. Pure logic, so new drivers
/// (from tools/nic-check reports) can be added and tested without the hardware.
/// </summary>
public static class VlanPropertyDetector
{
    private const int HighestVlanId = 4094;

    // Seen in real drivers. RegVlanid = Realtek PCIe GbE and Realtek Gaming 2.5GbE.
    private static readonly string[] KnownKeywords = ["VlanID", "RegVlanid"];

    public static VlanCapability Detect(IReadOnlyList<DriverProperty> properties)
    {
        // Without a display name the value is only a registry leftover, not a setting the driver offers.
        var visible = properties
            .Where(p => !string.IsNullOrWhiteSpace(p.Keyword) && !string.IsNullOrWhiteSpace(p.DisplayName))
            .ToList();

        DriverProperty? match = KnownKeywords
            .Select(known => visible.FirstOrDefault(p => string.Equals(p.Keyword, known, StringComparison.OrdinalIgnoreCase)))
            .FirstOrDefault(p => p is not null)
            ?? visible.FirstOrDefault(LooksLikeVlanId);

        if (match is null)
        {
            return VlanCapability.NotSupported;
        }

        return new VlanCapability
        {
            IsSupported = true,
            RegistryKeyword = match.Keyword,
            MinValue = ToInt(match.Min) ?? 0,
            MaxValue = Math.Min(ToInt(match.Max) ?? HighestVlanId, HighestVlanId),
            CurrentValue = ToInt(match.Value),
        };
    }

    /// <summary>
    /// Unknown driver: name contains "vlan" and "id", and the value is a number that can reach 4094.
    /// "*PriorityVLANTag" is an on/off option, not an ID; it has no numeric range.
    /// </summary>
    private static bool LooksLikeVlanId(DriverProperty property) =>
        (HasVlanAndId(property.Keyword) || HasVlanAndId(property.DisplayName))
        && !string.Equals(property.Keyword, "*PriorityVLANTag", StringComparison.OrdinalIgnoreCase)
        && ToInt(property.Max) >= HighestVlanId;

    private static bool HasVlanAndId(string? text) =>
        text is not null
        && text.Contains("vlan", StringComparison.OrdinalIgnoreCase)
        && text.Contains("id", StringComparison.OrdinalIgnoreCase);

    private static int? ToInt(string? text) => int.TryParse(text, out int value) ? value : null;
}
