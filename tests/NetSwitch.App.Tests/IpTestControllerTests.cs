using NetSwitch.App.Controllers;
using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Validation;

namespace NetSwitch.App.Tests;

public class IpTestControllerTests
{
    [Theory]
    [InlineData(null, true, "vlan0,dhcp")]
    [InlineData("VLAN-001", true, "vlan0,dhcp")] // driver without VLAN: nothing to reset
    [InlineData("VLAN-002", false, "vlan0")]
    [InlineData("VLAN-003", false, "vlan0")]
    public async Task ReturnToDhcp_ResetsVlanFirst(string? vlanError, bool expectedOk, string expectedCalls)
    {
        var fake = new FakeServices(vlanError);
        var controller = new IpTestController(fake, fake, new TemplateValidator(), NullAppLogger.Instance, new AdapterInfo { Alias = "Ethernet" });

        IpTestOutcome outcome = await controller.SetDhcpAsync();

        Assert.Equal(expectedOk, outcome.Ok);
        Assert.Equal(expectedCalls, string.Join(",", fake.Calls));
    }

    private sealed class FakeServices(string? vlanError) : IIpConfigService, IVlanService
    {
        public List<string> Calls { get; } = [];

        public Task<Result<bool>> SetStaticAsync(string alias, string ip, int prefixLength, string? gateway, CancellationToken ct = default) => Record("static");
        public Task<Result<bool>> SetDhcpAsync(string alias, CancellationToken ct = default) => Record("dhcp");
        public Task<Result<bool>> SetDnsAsync(string alias, string? dns1, string? dns2, CancellationToken ct = default) => Record("dns");
        public Task<Result<bool>> SetVlanAsync(string alias, int vlanId, CancellationToken ct = default) => Record($"vlan{vlanId}", vlanError);
        public Task<Result<VlanCapability>> GetCapabilityAsync(string alias, CancellationToken ct = default) => throw new NotSupportedException();

        private Task<Result<bool>> Record(string call, string? error = null)
        {
            Calls.Add(call);
            return Task.FromResult(error is null ? Result<bool>.Success(true) : Result<bool>.Failure(error, "x"));
        }
    }
}
