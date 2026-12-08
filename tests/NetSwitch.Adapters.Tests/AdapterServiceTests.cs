using NetSwitch.Core;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Shell;

namespace NetSwitch.Adapters.Tests;

public class AdapterServiceTests
{
    // Real output captured on the developer PC (Realtek, DHCP) + a disconnected Wi-Fi and a static adapter.
    private const string SampleJson = """
        [{"Alias":"Wi-Fi","Description":"Intel Wi-Fi 6","InterfaceIndex":7,"MacAddress":"AA-BB-CC-DD-EE-FF","Status":"Disconnected","IsPhysical":true,"IsWireless":true,"LinkSpeed":"0 bps","IsDhcp":true,"IpAddress":null,"PrefixLength":0,"Gateway":null,"IsDnsAutomatic":true,"DnsServers":[]},
         {"Alias":"Ethernet","Description":"Realtek PCIe GbE Family Controller","InterfaceIndex":4,"MacAddress":"D8-5E-D3-FB-20-D7","Status":"Up","IsPhysical":true,"IsWireless":false,"LinkSpeed":"1 Gbps","IsDhcp":true,"IpAddress":"192.168.101.14","PrefixLength":24,"Gateway":"192.168.101.1","IsDnsAutomatic":true,"DnsServers":["8.8.8.8","1.1.1.1"]},
         {"Alias":"vEthernet (WSL)","Description":"Hyper-V Virtual Ethernet Adapter","InterfaceIndex":30,"MacAddress":"00-15-5D-00-00-01","Status":"Up","IsPhysical":false,"IsWireless":false,"LinkSpeed":"10 Gbps","IsDhcp":false,"IpAddress":"172.20.0.1","PrefixLength":20,"Gateway":null,"IsDnsAutomatic":true,"DnsServers":[]}]
        """;

    [Fact]
    public void ParseAdapters_MapsFieldsAndSortsPhysicalUpFirst()
    {
        Result<IReadOnlyList<AdapterInfo>> result = AdapterService.ParseAdapters(SampleJson);

        Assert.True(result.Ok);
        IReadOnlyList<AdapterInfo> list = result.Value!;
        Assert.Equal(new[] { "Ethernet", "Wi-Fi", "vEthernet (WSL)" }, list.Select(a => a.Alias).ToArray());

        AdapterInfo ethernet = list[0];
        Assert.Equal(AdapterStatus.Up, ethernet.Status);
        Assert.Equal("192.168.101.14", ethernet.IpAddress);
        Assert.Equal(24, ethernet.PrefixLength);
        Assert.Equal("192.168.101.1", ethernet.Gateway);
        Assert.Equal(new[] { "8.8.8.8", "1.1.1.1" }, ethernet.DnsServers);
        Assert.True(ethernet.IsDhcp);
        Assert.True(ethernet.IsDnsAutomatic);

        AdapterInfo wifi = list[1];
        Assert.Equal(AdapterStatus.Disconnected, wifi.Status);
        Assert.Null(wifi.IpAddress);
        Assert.Empty(wifi.DnsServers);
    }

    [Fact]
    public void ParseAdapters_EmptyArray_IsOkAndEmpty()
    {
        Result<IReadOnlyList<AdapterInfo>> result = AdapterService.ParseAdapters("[]");

        Assert.True(result.Ok);
        Assert.Empty(result.Value!);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"Alias\":\"x\"}")] // object instead of array
    public void ParseAdapters_BadOutput_IsAdp002(string output)
    {
        Result<IReadOnlyList<AdapterInfo>> result = AdapterService.ParseAdapters(output);

        Assert.False(result.Ok);
        Assert.Equal("ADP-002", result.Error!.Code);
    }

    [Fact]
    public void ParseAdapters_GatewayZero_IsTreatedAsNoGateway()
    {
        string json = """[{"Alias":"Ethernet","Status":"Up","Gateway":"0.0.0.0"}]""";

        Assert.Null(AdapterService.ParseAdapters(json).Value![0].Gateway);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void BuildScript_PhysicalSwitchOnlyWhenRequested(bool physicalOnly, bool expectSwitch)
    {
        string script = AdapterService.BuildScript(physicalOnly);

        Assert.Equal(expectSwitch, script.Contains("@(Get-NetAdapter -Physical))"));
        Assert.DoesNotContain("__PHYSICAL_FILTER__", script);
    }

    [Fact]
    public async Task GetAdapters_UsesRunnerOutput()
    {
        var runner = FakePowerShellRunner.Returning(SampleJson);
        var service = new AdapterService(runner, NullAppLogger.Instance);

        Result<IReadOnlyList<AdapterInfo>> result = await service.GetAdaptersAsync();

        Assert.True(result.Ok);
        Assert.Equal(3, result.Value!.Count);
        Assert.Contains("Get-NetAdapter -Physical", runner.LastScript);
    }

    [Fact]
    public async Task GetAdapters_RunnerFails_PassesErrorThrough()
    {
        var runner = new FakePowerShellRunner(Result<PowerShellResult>.Failure("PS-002", "timeout"));
        var service = new AdapterService(runner, NullAppLogger.Instance);

        Result<IReadOnlyList<AdapterInfo>> result = await service.GetAdaptersAsync();

        Assert.False(result.Ok);
        Assert.Equal("PS-002", result.Error!.Code);
    }

    [Fact]
    public async Task RealPowerShell_ReturnsParsableOutput()
    {
        // Integration test on this Windows machine (read-only).
        var service = new AdapterService(new PowerShellRunner(NullAppLogger.Instance), NullAppLogger.Instance);

        Result<IReadOnlyList<AdapterInfo>> result = await service.GetAdaptersAsync(physicalOnly: false);

        Assert.True(result.Ok, result.Error?.ToString());
        Assert.All(result.Value!, a => Assert.False(string.IsNullOrEmpty(a.Alias)));
    }

    [Fact]
    public async Task HealthCheck_NoWiredAdapter_IsWarning()
    {
        string onlyWifi = """[{"Alias":"Wi-Fi","Status":"Up","IsPhysical":true,"IsWireless":true}]""";
        var check = new AdaptersHealthCheck(new AdapterService(FakePowerShellRunner.Returning(onlyWifi), NullAppLogger.Instance));

        HealthResult result = await check.CheckAsync();

        Assert.Equal(HealthStatus.Warning, result.Status);
    }
}
