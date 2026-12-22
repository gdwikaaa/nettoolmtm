using NetSwitch.Core;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Validation;

namespace NetSwitch.Orchestration.Tests;

public class ApplyOrchestratorTests
{
    private static readonly NetworkTemplate Vlan69 = new()
    {
        Name = "VLAN 69", IpAddress = "192.168.69.10", Gateway = "192.168.69.1", Dns1 = "9.9.9.9", VlanId = 69,
    };

    private static readonly NetworkTemplate Dhcp = new() { Name = "DHCP", UseDhcp = true, DnsAuto = true };

    private readonly FakePc _pc = new();
    private readonly ApplyOrchestrator _orchestrator;

    public ApplyOrchestratorTests() => _orchestrator = new ApplyOrchestrator(
        new TemplateValidator(), _pc, _pc, _pc, _pc, _pc, NullAppLogger.Instance, retryDelay: TimeSpan.Zero);

    /// <summary>Progress&lt;T&gt; calls back later on another thread; tests need it directly.</summary>
    private sealed class StepList : List<ApplyStep>, IProgress<ApplyStep>
    {
        public void Report(ApplyStep value) => Add(value);
    }

    [Fact]
    public async Task Apply_RunsStepsInOrder()
    {
        var steps = new StepList();

        Result<ApplyReport> result = await _orchestrator.ApplyAsync(Vlan69, "Ethernet", steps);

        Assert.True(result.Ok, result.Error?.ToString());
        Assert.Equal(["snapshot", "vlan 69", "static 192.168.69.10", "dns 9.9.9.9", "ping 192.168.69.1"], _pc.Calls);
        Assert.Equal(69, result.Value!.Final!.VlanId);
        Assert.Equal(888, _pc.Snapshots.Single().VlanId);
        Assert.Equal(Enumerable.Range(1, 7), steps.Where(s => s.Status == ApplyStepStatus.Ok).Select(s => s.Number));
    }

    [Fact]
    public async Task Rollback_RestoresEverything_AndCanBeRepeated()
    {
        AdapterInfo original = _pc.State;
        await _orchestrator.ApplyAsync(Vlan69, "Ethernet");

        for (int i = 0; i < 2; i++)
        {
            Assert.True((await _orchestrator.RollbackAsync("Ethernet")).Ok);
            Assert.Equal(original with { DnsServers = [] }, _pc.State with { DnsServers = [] });
            Assert.Equal(original.DnsServers, _pc.State.DnsServers);
        }

        Assert.Single(_pc.Snapshots); // rollback made no new snapshot
    }

    [Fact]
    public async Task Rollback_ToDhcp()
    {
        await _pc.SetDhcpAsync("Ethernet");
        await _orchestrator.ApplyAsync(Vlan69, "Ethernet");

        Assert.True((await _orchestrator.RollbackAsync("Ethernet")).Ok);
        Assert.True(_pc.State is { IsDhcp: true, IsDnsAutomatic: true, VlanId: 888 });
    }

    [Fact]
    public async Task Rollback_WithoutSnapshot_IsSnap001() =>
        Assert.Equal("SNAP-001", (await _orchestrator.RollbackAsync("Ethernet")).Error?.Code);

    [Fact]
    public async Task SameVlan_IsNotSetAgain()
    {
        await _orchestrator.ApplyAsync(Vlan69 with { VlanId = 888 }, "Ethernet");

        Assert.DoesNotContain(_pc.Calls, c => c.StartsWith("vlan"));
    }

    [Theory]
    [InlineData("snapshot", "SNAP-002", false, "snapshot")]
    [InlineData("vlan", "VLAN-003", true, "vlan 69")]
    [InlineData("static", "NET-001", true, "static 192.168.69.10")]
    [InlineData("dns", "NET-002", true, "dns 9.9.9.9")]
    public async Task FailedStep_StopsTheFlow(string failingCall, string code, bool changesStarted, string lastCall)
    {
        _pc.Errors[failingCall] = code;

        Result<ApplyReport> result = await _orchestrator.ApplyAsync(Vlan69, "Ethernet");

        Assert.Equal(code, result.Error?.Code);
        Assert.Equal(changesStarted, result.Value!.ChangesStarted);
        Assert.Equal(lastCall, _pc.Calls[^1]);
    }

    [Fact]
    public async Task ProblemsFoundBeforeChanging_TouchNothing()
    {
        Assert.Equal("VAL-004", (await _orchestrator.ApplyAsync(Vlan69 with { IpAddress = "x" }, "Ethernet")).Error?.Code);
        Assert.Equal("ADP-001", (await _orchestrator.ApplyAsync(Vlan69, "Ethernet 9")).Error?.Code);
        _pc.VlanSupported = false;
        Assert.Equal("VLAN-001", (await _orchestrator.ApplyAsync(Vlan69, "Ethernet")).Error?.Code);

        Assert.Empty(_pc.Calls);
    }

    [Fact]
    public async Task AdapterWithoutVlan_UntaggedTemplate_Works()
    {
        _pc.VlanSupported = false;
        _pc.State = _pc.State with { VlanId = null };

        Assert.True((await _orchestrator.ApplyAsync(Dhcp, "Ethernet")).Ok);
        Assert.Equal(["snapshot", "dhcp", "ping 192.168.0.1"], _pc.Calls);
    }

    [Fact]
    public async Task WindowsIgnoredTheChange_IsApply001()
    {
        _pc.IgnoreChanges = true;

        Result<ApplyReport> result = await _orchestrator.ApplyAsync(Vlan69, "Ethernet");

        Assert.Equal("APPLY-001", result.Error?.Code);
        Assert.Contains("192.168.69.10/24", result.Error!.Message);
        Assert.True(result.Value!.ChangesStarted);
    }

    [Fact]
    public async Task Dhcp_WithoutServer_IsOkWithWarning()
    {
        _pc.DhcpLease = null;
        var steps = new StepList();

        Result<ApplyReport> result = await _orchestrator.ApplyAsync(Dhcp, "Ethernet", steps);

        Assert.True(result.Ok);
        Assert.Contains(steps, s => s is { Number: 6, Status: ApplyStepStatus.Warning });
        Assert.Empty(result.Value!.Pings);
    }

    [Theory]
    [InlineData(3, PingStatus.Success)]    // recovers during the retries
    [InlineData(100, PingStatus.TimedOut)] // never answers → still a successful apply
    public async Task Ping_IsRetried_AndNeverFailsTheApply(int failedPings, PingStatus expected)
    {
        _pc.FailedPings = failedPings;

        Result<ApplyReport> result = await _orchestrator.ApplyAsync(Vlan69 with { PingTargets = ["10.44.77.200"] }, "Ethernet");

        Assert.True(result.Ok);
        PingResult ping = Assert.Single(result.Value!.Pings);
        Assert.Equal(("10.44.77.200", expected), (ping.Host, ping.Status));
    }

    [Fact]
    public async Task SecondApplyAtTheSameTime_IsRefused()
    {
        var gate = new TaskCompletionSource();
        _pc.Gate = gate.Task;
        Task<Result<ApplyReport>> first = _orchestrator.ApplyAsync(Vlan69, "Ethernet");

        Assert.Equal("APPLY-002", (await _orchestrator.ApplyAsync(Dhcp, "Ethernet")).Error?.Code);

        gate.SetResult();
        Assert.True((await first).Ok);
        Assert.True((await _orchestrator.ApplyAsync(Dhcp, "Ethernet")).Ok); // free again
    }

    [Fact]
    public void Compare_NoLink_IgnoresHiddenGateway()
    {
        var actual = new AdapterInfo { Status = AdapterStatus.Disconnected, IpAddress = "192.168.69.10", PrefixLength = 24, DnsServers = ["9.9.9.9"], VlanId = 69 };

        Assert.Empty(ConfigComparer.Differences(Vlan69, actual));
        Assert.Single(ConfigComparer.Differences(Vlan69, actual with { Status = AdapterStatus.Up }));
    }
}
