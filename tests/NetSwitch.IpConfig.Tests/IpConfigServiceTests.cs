using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Shell;

namespace NetSwitch.IpConfig.Tests;

public class IpConfigServiceTests
{
    private static IIpConfigService Create(IPowerShellRunner runner, bool netsh) =>
        netsh ? new NetshIpConfigService(runner, NullAppLogger.Instance) : new IpConfigService(runner, NullAppLogger.Instance);

    [Fact]
    public async Task SetStatic_RemovesOldConfigBeforeAddingNew()
    {
        var runner = FakePowerShellRunner.Ok();

        Result<bool> result = await Create(runner, netsh: false).SetStaticAsync("Ethernet 2", "192.168.69.10", 24, "192.168.69.1");

        Assert.True(result.Ok);
        string script = Assert.Single(runner.Scripts);
        int dhcpOff = script.IndexOf("-Dhcp Disabled", StringComparison.Ordinal);
        int removeIp = script.IndexOf("Remove-NetIPAddress", StringComparison.Ordinal);
        int removeRoute = script.IndexOf("Remove-NetRoute", StringComparison.Ordinal);
        int add = script.IndexOf("New-NetIPAddress", StringComparison.Ordinal);
        Assert.True(0 < dhcpOff && dhcpOff < removeIp && removeIp < removeRoute && removeRoute < add);
        Assert.Contains("$_.Name -eq 'Ethernet 2'", script);
        Assert.Contains("-IPAddress '192.168.69.10' -PrefixLength 24 -DefaultGateway '192.168.69.1'", script);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task SetStatic_WithoutGateway_OmitsIt(string? gateway)
    {
        var cmdlet = FakePowerShellRunner.Ok();
        var netsh = FakePowerShellRunner.Ok();

        await Create(cmdlet, netsh: false).SetStaticAsync("Ethernet", "10.44.77.201", 24, gateway);
        await Create(netsh, netsh: true).SetStaticAsync("Ethernet", "10.44.77.201", 24, gateway);

        Assert.DoesNotContain("-DefaultGateway", cmdlet.Scripts[0]);
        Assert.Contains("'mask=255.255.255.0' 'gateway=none'", netsh.Scripts[0]);
    }

    [Theory]
    [InlineData("10.44.77.300", 24, null)]
    [InlineData("10.44.77.201", 0, null)]
    [InlineData("10.44.77.201", 33, null)]
    [InlineData("10.44.77.201", 24, "abc")]
    [InlineData("10.44.77.201", 24, "10.44.78.1")]
    public async Task SetStatic_BadInput_IsNet003_AndRunsNothing(string ip, int prefix, string? gateway)
    {
        foreach (bool netsh in new[] { false, true })
        {
            var runner = FakePowerShellRunner.Ok();

            Result<bool> result = await Create(runner, netsh).SetStaticAsync("Ethernet", ip, prefix, gateway);

            Assert.Equal("NET-003", result.Error?.Code);
            Assert.Empty(runner.Scripts);
        }
    }

    [Fact]
    public async Task SetDns_TwoServers()
    {
        var cmdlet = FakePowerShellRunner.Ok();
        var netsh = FakePowerShellRunner.Ok();

        await Create(cmdlet, netsh: false).SetDnsAsync("Ethernet", "8.8.8.8", "1.1.1.1");
        await Create(netsh, netsh: true).SetDnsAsync("Ethernet", "8.8.8.8", "1.1.1.1");

        Assert.Contains("-ServerAddresses @('8.8.8.8', '1.1.1.1')", cmdlet.Scripts[0]);
        Assert.Contains("'address=1.1.1.1' 'index=2'", netsh.Scripts[0]);
    }

    [Theory]
    [InlineData(null, "1.1.1.1")]
    [InlineData("8.8.8", null)]
    [InlineData("8.8.8.8", "x")]
    public async Task SetDns_BadInput_IsNet003(string? dns1, string? dns2)
    {
        var runner = FakePowerShellRunner.Ok();

        Result<bool> result = await Create(runner, netsh: false).SetDnsAsync("Ethernet", dns1, dns2);

        Assert.Equal("NET-003", result.Error?.Code);
        Assert.Empty(runner.Scripts);
    }

    [Fact]
    public async Task SetDhcp_AlsoResetsDns()
    {
        var runner = FakePowerShellRunner.Ok();

        Result<bool> result = await Create(runner, netsh: false).SetDhcpAsync("Ethernet");

        Assert.True(result.Ok);
        Assert.Equal(2, runner.Scripts.Count);
        Assert.Contains("-Dhcp Enabled", runner.Scripts[0]);
        Assert.Contains("-ResetServerAddresses", runner.Scripts[1]);
    }

    [Theory]
    [InlineData("PS-003", "Access is denied.", "NET-001")]
    [InlineData("PS-003", "NETSWITCH_ADAPTER_NOT_FOUND", "ADP-001")]
    [InlineData("PS-003", "NETSWITCH_IPV4_NOT_READY", "NET-004")]
    [InlineData("PS-002", "", "PS-002")]
    public async Task RunnerErrors_AreMapped(string psCode, string detail, string expected)
    {
        Result<bool> result = await Create(FakePowerShellRunner.Failing(psCode, detail), netsh: false)
            .SetStaticAsync("Ethernet", "10.44.77.201", 24, null);

        Assert.Equal(expected, result.Error?.Code);
    }

    [Fact]
    public async Task Dns_CmdletError_IsNet002()
    {
        Result<bool> result = await Create(FakePowerShellRunner.Failing("PS-003", "boom"), netsh: false)
            .SetDnsAsync("Ethernet", null, null);

        Assert.Equal("NET-002", result.Error?.Code);
    }

    [Fact]
    public async Task RealPowerShell_UnknownAdapter_IsAdp001()
    {
        // Real PowerShell, but the adapter does not exist, so nothing can be changed.
        // The name also proves that quotes, $() and wildcards are taken literally.
        const string alias = "*' $(throw 'x') [no-such-adapter]";
        // Task.WhenAll: all six PowerShell runs at the same time instead of one after another.
        var runner = new PowerShellRunner(NullAppLogger.Instance);
        Result<bool>[] results = await Task.WhenAll(new[] { false, true }
            .Select(netsh => Create(runner, netsh))
            .SelectMany(service => new[]
            {
                service.SetStaticAsync(alias, "10.44.77.201", 24, "10.44.77.1"),
                service.SetDhcpAsync(alias),
                service.SetDnsAsync(alias, "8.8.8.8", "1.1.1.1"),
            }));

        Assert.Equal(6, results.Length);
        Assert.All(results, result => Assert.Equal("ADP-001", result.Error?.Code));
    }

    [Theory]
    [InlineData("NET-001", true)]
    [InlineData("NET-002", true)]
    [InlineData("NET-003", false)]
    [InlineData("NET-004", false)]
    [InlineData("ADP-001", false)]
    [InlineData("PS-002", false)]
    public async Task Fallback_OnlyWhenWindowsRejectedTheChange(string code, bool expectBackup)
    {
        var backup = new FakeIpConfigService(Result<bool>.Success(true));
        var service = new FallbackIpConfigService(
            new FakeIpConfigService(Result<bool>.Failure(code, "x")), backup, NullAppLogger.Instance);

        Result<bool> result = await service.SetDhcpAsync("Ethernet");

        Assert.Equal(expectBackup, result.Ok);
        Assert.Equal(expectBackup ? 1 : 0, backup.Calls);
    }

    [Fact]
    public async Task Fallback_BothFail_ReturnsFirstErrorWithBothDetails()
    {
        var service = new FallbackIpConfigService(
            new FakeIpConfigService(Result<bool>.Failure("NET-001", "first", "detail-1")),
            new FakeIpConfigService(Result<bool>.Failure("NET-001", "second", "detail-2")), NullAppLogger.Instance);

        Result<bool> result = await service.SetDhcpAsync("Ethernet");

        Assert.Equal("first", result.Error?.Message);
        Assert.Contains("detail-1", result.Error?.Detail);
        Assert.Contains("detail-2", result.Error?.Detail);
    }

    [Theory]
    [InlineData("", HealthStatus.Ok)]
    [InlineData("DHCP_STOPPED", HealthStatus.Warning)]
    [InlineData("New-NetIPAddress", HealthStatus.Error)]
    public async Task HealthCheck_ReadsScriptOutput(string stdout, HealthStatus expected)
    {
        HealthResult result = await new IpConfigHealthCheck(FakePowerShellRunner.Ok(stdout)).CheckAsync();

        Assert.Equal(expected, result.Status);
    }
}
