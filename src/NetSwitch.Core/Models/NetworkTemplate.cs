namespace NetSwitch.Core.Models;

/// <summary>
/// One saved network setting that can be applied with one click.
/// Intentionally has NO adapter name: adapter names differ per machine,
/// the selected adapter is stored in the local settings.json instead.
/// </summary>
public sealed record NetworkTemplate
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string? Group { get; init; }            // e.g. "Ruijie", "Kantor", "Lab"
    public string? Description { get; init; }

    public bool UseDhcp { get; init; }
    public string? IpAddress { get; init; }
    public int PrefixLength { get; init; } = 24;    // UI also shows it as 255.255.255.0
    public string? Gateway { get; init; }           // empty = no gateway

    public bool DnsAuto { get; init; }
    public string? Dns1 { get; init; }
    public string? Dns2 { get; init; }

    public int VlanId { get; init; }                // 0 = untagged

    public IReadOnlyList<string> PingTargets { get; init; } = [];  // empty = ping the gateway
    public bool PingAfterApply { get; init; } = true;
    public int SortOrder { get; init; }
}
