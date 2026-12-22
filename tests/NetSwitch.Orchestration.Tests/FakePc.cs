using System.Runtime.CompilerServices;
using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Models;

namespace NetSwitch.Orchestration.Tests;

/// <summary>
/// A pretend PC with one adapter: it plays all services and really "changes" its own state,
/// so the whole flow (including verify and rollback) runs without touching the network.
/// </summary>
internal sealed class FakePc : IAdapterService, IVlanService, IIpConfigService, ISnapshotService, IPingService
{
    public AdapterInfo State { get; set; } = new()
    {
        Alias = "Ethernet", Status = AdapterStatus.Up, IpAddress = "10.1.106.254", PrefixLength = 24, Gateway = "10.1.106.1",
        DnsServers = ["8.8.8.8", "1.1.1.1"], VlanId = 888,
    };

    public bool VlanSupported { get; set; } = true;
    public string? DhcpLease { get; set; } = "192.168.0.50";
    public int FailedPings { get; set; }

    /// <summary>Call name → error code to return, e.g. ["static"] = "NET-001".</summary>
    public Dictionary<string, string> Errors { get; } = [];

    /// <summary>When set, SetStatic waits for it (to test two applies at once).</summary>
    public Task? Gate { get; set; }
    public bool IgnoreChanges { get; set; }
    public List<string> Calls { get; } = [];
    public List<AdapterInfo> Snapshots { get; } = [];

    private Result<bool> Change(string call, Func<AdapterInfo, AdapterInfo> change)
    {
        Calls.Add(call);
        if (Errors.TryGetValue(call.Split(' ')[0], out string? code))
        {
            return Result<bool>.Failure(code, "x");
        }

        State = IgnoreChanges ? State : change(State);
        return Result<bool>.Success(true);
    }

    public Task<Result<IReadOnlyList<AdapterInfo>>> GetAdaptersAsync(bool physicalOnly = true, CancellationToken ct = default) =>
        Task.FromResult(Result<IReadOnlyList<AdapterInfo>>.Success([State with { VlanId = null }])); // like the real AdapterService

    public Task<Result<VlanCapability>> GetCapabilityAsync(string alias, CancellationToken ct = default) =>
        Task.FromResult(Result<VlanCapability>.Success(VlanSupported
            ? new VlanCapability { IsSupported = true, MaxValue = 4094, CurrentValue = State.VlanId }
            : VlanCapability.NotSupported));

    public Task<Result<bool>> SetVlanAsync(string alias, int vlanId, CancellationToken ct = default) =>
        Task.FromResult(Change($"vlan {vlanId}", s => s with { VlanId = vlanId }));

    public async Task<Result<bool>> SetStaticAsync(string alias, string ip, int prefixLength, string? gateway, CancellationToken ct = default)
    {
        await (Gate ?? Task.CompletedTask);
        return Change($"static {ip}", s => s with { IsDhcp = false, IpAddress = ip, PrefixLength = prefixLength, Gateway = gateway });
    }

    public Task<Result<bool>> SetDhcpAsync(string alias, CancellationToken ct = default) =>
        Task.FromResult(Change("dhcp", s => s with
        {
            IsDhcp = true, IpAddress = DhcpLease, Gateway = DhcpLease is null ? null : "192.168.0.1", IsDnsAutomatic = true, DnsServers = [],
        }));

    public Task<Result<bool>> SetDnsAsync(string alias, string? dns1, string? dns2, CancellationToken ct = default) =>
        Task.FromResult(Change($"dns {dns1}", s => s with
        {
            IsDnsAutomatic = dns1 is null, DnsServers = new[] { dns1, dns2 }.OfType<string>().ToList(),
        }));

    public Task<Result<string>> SaveAsync(AdapterInfo current, CancellationToken ct = default)
    {
        Calls.Add("snapshot");
        if (Errors.TryGetValue("snapshot", out string? code))
        {
            return Task.FromResult(Result<string>.Failure(code, "x"));
        }

        Snapshots.Add(current);
        return Task.FromResult(Result<string>.Success("path"));
    }

    public Task<Result<AdapterInfo>> LoadLatestAsync(string alias, CancellationToken ct = default) =>
        Task.FromResult(Snapshots.Count == 0 ? Result<AdapterInfo>.Failure("SNAP-001", "x") : Result<AdapterInfo>.Success(Snapshots[^1]));

    public Task<PingResult> PingOnceAsync(string host, int timeoutMs = 1000, CancellationToken ct = default)
    {
        Calls.Add($"ping {host}");
        return Task.FromResult(new PingResult { Host = host, Status = FailedPings-- > 0 ? PingStatus.TimedOut : PingStatus.Success, RoundtripMs = 1 });
    }

    public async Task<IReadOnlyList<PingResult>> PingManyAsync(IEnumerable<string> hosts, int timeoutMs = 1000, CancellationToken ct = default) =>
        await Task.WhenAll(hosts.Select(h => PingOnceAsync(h, timeoutMs, ct)));

    public async IAsyncEnumerable<PingResult> PingContinuousAsync(
        string host, int intervalMs = 1000, int timeoutMs = 1000, [EnumeratorCancellation] CancellationToken ct = default)
    {
        await Task.CompletedTask;
        yield break;
    }
}
