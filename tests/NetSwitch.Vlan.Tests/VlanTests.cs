using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Shell;

namespace NetSwitch.Vlan.Tests;

/// <summary>Gives the prepared answers in order and records the scripts; never touches a real adapter.</summary>
internal sealed class FakePowerShellRunner(params Result<PowerShellResult>[] answers) : IPowerShellRunner
{
    public List<string> Scripts { get; } = [];

    public static Result<PowerShellResult> Ok(string stdout = "") =>
        Result<PowerShellResult>.Success(new PowerShellResult(stdout, "", 0, TimeSpan.Zero));

    public static Result<PowerShellResult> Fail(string code, string detail) =>
        Result<PowerShellResult>.Failure(code, "failed", detail);

    public Task<Result<PowerShellResult>> RunAsync(string script, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        Scripts.Add(script);
        return Task.FromResult(answers[Scripts.Count - 1]);
    }
}

public class VlanTests
{
    // Real values from the Realtek Gaming 2.5GbE (driver 10.79) in the office PC.
    private const string RealtekJson = """
        [{"Keyword":"*PriorityVLANTag","DisplayName":"Priority & VLAN","Value":"3","Min":"","Max":""},
         {"Keyword":"RegVlanid","DisplayName":"VLAN ID","Value":"888","Min":"0","Max":"4094"}]
        """;

    private static VlanService Create(IPowerShellRunner runner) => new(runner, NullAppLogger.Instance);

    [Fact]
    public async Task Capability_Realtek_UsesRegVlanid()
    {
        Result<VlanCapability> result = await Create(new FakePowerShellRunner(FakePowerShellRunner.Ok(RealtekJson))).GetCapabilityAsync("Ethernet");

        Assert.Equal(
            new VlanCapability { IsSupported = true, RegistryKeyword = "RegVlanid", MinValue = 0, MaxValue = 4094, CurrentValue = 888 },
            result.Value);
    }

    [Theory]
    [InlineData("VlanID", "VLAN ID", "4095", true)]           // known keyword; max is capped to 4094
    [InlineData("VlanID", "", "", false)]                     // hidden registry leftover
    [InlineData("AdapterVlanIdent", "Vlan", "4094", true)]    // unknown driver, found by name + range
    [InlineData("SomethingElse", "VLAN Identifier", "4095", true)]
    [InlineData("VlanIdFilter", "VLAN ID Filter", "1", false)] // on/off option
    [InlineData("*PriorityVLANTag", "Priority & VLAN", "", false)]
    public void Detect(string keyword, string displayName, string max, bool expected)
    {
        VlanCapability capability = VlanPropertyDetector.Detect([new DriverProperty(keyword, displayName, "0", "0", max)]);

        Assert.Equal(expected, capability.IsSupported);
        Assert.Equal(expected ? 4094 : 0, capability.MaxValue);
    }

    [Fact]
    public async Task Capability_BadJson_IsVlan005() =>
        Assert.Equal("VLAN-005", (await Create(new FakePowerShellRunner(FakePowerShellRunner.Ok("oops"))).GetCapabilityAsync("Ethernet")).Error?.Code);

    [Fact]
    public async Task Set_ChangesDetectedKeyword_ThenWaits()
    {
        var runner = new FakePowerShellRunner(FakePowerShellRunner.Ok(RealtekJson), FakePowerShellRunner.Ok());

        Result<bool> result = await Create(runner).SetVlanAsync("Ethernet", 69);

        Assert.True(result.Ok);
        string script = runner.Scripts[1];
        Assert.Contains("-eq 'RegVlanid' } | Set-NetAdapterAdvancedProperty -RegistryValue '69'", script);
        Assert.True(script.IndexOf("Set-NetAdapterAdvancedProperty", StringComparison.Ordinal)
            < script.IndexOf("Get-NetIPInterface", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(RealtekJson, 888, null)]       // same value → no restart
    [InlineData(RealtekJson, 4095, "VLAN-004")]
    [InlineData(RealtekJson, -1, "VLAN-004")]
    [InlineData("[]", 69, "VLAN-001")]
    public async Task Set_WithoutTouchingAdapter(string json, int vlanId, string? expectedCode)
    {
        var runner = new FakePowerShellRunner(FakePowerShellRunner.Ok(json));

        Result<bool> result = await Create(runner).SetVlanAsync("Ethernet", vlanId);

        Assert.Equal(expectedCode, result.Error?.Code);
        Assert.Single(runner.Scripts); // only the probe
    }

    [Theory]
    [InlineData("PS-003", "Access is denied.", "VLAN-002")]
    [InlineData("PS-003", "NETSWITCH_ADAPTER_NOT_UP", "VLAN-003")]
    [InlineData("PS-003", "NETSWITCH_ADAPTER_NOT_FOUND", "ADP-001")]
    [InlineData("PS-002", "", "PS-002")]
    public async Task Set_ErrorsAreMapped(string psCode, string detail, string expected)
    {
        var runner = new FakePowerShellRunner(FakePowerShellRunner.Ok(RealtekJson), FakePowerShellRunner.Fail(psCode, detail));

        Assert.Equal(expected, (await Create(runner).SetVlanAsync("Ethernet", 69)).Error?.Code);
    }

    [Fact]
    public async Task RealPowerShell_UnknownAdapter_IsNotFound()
    {
        // The adapter does not exist, so nothing can change; this proves both scripts parse and the name is literal.
        const string alias = "*' $(throw 'x') [no-such-adapter]";
        var runner = new PowerShellRunner(NullAppLogger.Instance);

        Task<Result<VlanCapability>> probe = Create(runner).GetCapabilityAsync(alias);
        Task<Result<PowerShellResult>> set = runner.RunAsync(VlanService.BuildSetScript(alias, "RegVlanid", 69));
        await Task.WhenAll(probe, set);

        Assert.Equal("ADP-001", (await probe).Error?.Code);
        Assert.Equal(AdapterScript.NotFoundMarker, (await set).Error?.Detail);
    }

    [Theory]
    [InlineData(RealtekJson, HealthStatus.Ok)]
    [InlineData("[]", HealthStatus.Warning)]
    [InlineData("oops", HealthStatus.Error)]
    public async Task HealthCheck_ReportsSupport(string json, HealthStatus expected)
    {
        var check = new VlanHealthCheck(new OneAdapter(), Create(new FakePowerShellRunner(FakePowerShellRunner.Ok(json))));

        Assert.Equal(expected, (await check.CheckAsync()).Status);
    }

    private sealed class OneAdapter : IAdapterService
    {
        public Task<Result<IReadOnlyList<AdapterInfo>>> GetAdaptersAsync(bool physicalOnly = true, CancellationToken ct = default) =>
            Task.FromResult(Result<IReadOnlyList<AdapterInfo>>.Success([new AdapterInfo { Alias = "Ethernet", IsPhysical = true }]));
    }
}
