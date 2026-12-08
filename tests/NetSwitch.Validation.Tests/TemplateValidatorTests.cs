using NetSwitch.Core.Models;

namespace NetSwitch.Validation.Tests;

public class TemplateValidatorTests
{
    private readonly TemplateValidator _validator = new();

    // A valid static template; each test changes one thing with `with { ... }`.
    private static readonly NetworkTemplate Valid = new()
    {
        Name = "VLAN 1069",
        IpAddress = "192.168.69.100",
        PrefixLength = 24,
        Gateway = "192.168.69.1",
        Dns1 = "8.8.8.8",
        Dns2 = "1.1.1.1",
        VlanId = 1069,
        PingTargets = ["192.168.69.1", "router.local"],
    };

    private string[] Codes(NetworkTemplate template, IEnumerable<NetworkTemplate>? others = null) =>
        _validator.Validate(template, others).Select(e => e.Error.Code).ToArray();

    // ---------- valid templates (from PLAN.md examples) ----------

    [Fact]
    public void ValidStaticTemplate_HasNoErrors()
    {
        Assert.Empty(Codes(Valid));
    }

    [Fact]
    public void RuijieTemplate_WithoutGatewayAndDns_IsValid()
    {
        var ruijie = new NetworkTemplate
        {
            Name = "Ruijie default",
            IpAddress = "10.44.77.201",
            PrefixLength = 24,
            PingTargets = ["10.44.77.200"],
        };

        Assert.Empty(Codes(ruijie));
    }

    [Fact]
    public void DhcpTemplate_IgnoresEmptyIpFields()
    {
        var dhcp = new NetworkTemplate { Name = "DHCP", UseDhcp = true, DnsAuto = true, IpAddress = null, Gateway = "garbage" };

        Assert.Empty(Codes(dhcp));
    }

    [Fact]
    public void DnsAuto_IgnoresDnsFields()
    {
        Assert.Empty(Codes(Valid with { DnsAuto = true, Dns1 = "garbage", Dns2 = "garbage" }));
    }

    // ---------- name ----------

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyName_IsVal001(string name)
    {
        Assert.Contains("VAL-001", Codes(Valid with { Name = name }));
    }

    [Fact]
    public void DuplicateName_CaseInsensitive_IsVal002()
    {
        var other = Valid with { Id = Guid.NewGuid(), Name = " vlan 1069 " };

        Assert.Contains("VAL-002", Codes(Valid, [other]));
    }

    [Fact]
    public void SameTemplateInList_IsNotDuplicate()
    {
        // When editing, the list contains the template itself (same Id).
        Assert.Empty(Codes(Valid, [Valid]));
    }

    // ---------- IP & prefix ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("192.168.69")]
    [InlineData("192.168.69.300")]
    public void MissingOrInvalidIp_IsVal004(string? ip)
    {
        Assert.Contains("VAL-004", Codes(Valid with { IpAddress = ip }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(33)]
    [InlineData(-1)]
    public void PrefixOutOfRange_IsVal005(int prefix)
    {
        Assert.Contains("VAL-005", Codes(Valid with { PrefixLength = prefix }));
    }

    [Theory]
    [InlineData("192.168.69.0")]
    [InlineData("192.168.69.255")]
    public void NetworkOrBroadcastIp_IsVal006(string ip)
    {
        Assert.Contains("VAL-006", Codes(Valid with { IpAddress = ip }));
    }

    [Fact]
    public void Prefix31_AllowsBothAddresses()
    {
        var p2p = Valid with { IpAddress = "10.0.0.0", PrefixLength = 31, Gateway = "10.0.0.1" };

        Assert.Empty(Codes(p2p));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("0.0.0.5")]
    [InlineData("224.0.0.1")]
    public void ReservedIp_IsVal007(string ip)
    {
        Assert.Contains("VAL-007", Codes(Valid with { IpAddress = ip }));
    }

    // ---------- gateway ----------

    [Fact]
    public void GatewayInOtherSubnet_IsVal003()
    {
        Assert.Equal(new[] { "VAL-003" }, Codes(Valid with { Gateway = "192.168.70.1" }));
    }

    [Theory]
    [InlineData("192.168.69")]
    [InlineData("127.0.0.1")]
    [InlineData("192.168.69.255")] // broadcast of the subnet
    public void InvalidGateway_IsVal008(string gateway)
    {
        Assert.Contains("VAL-008", Codes(Valid with { Gateway = gateway }));
    }

    [Fact]
    public void GatewayEqualsIp_IsVal009()
    {
        Assert.Contains("VAL-009", Codes(Valid with { Gateway = "192.168.69.100" }));
    }

    [Fact]
    public void InvalidIp_DoesNotAlsoReportSubnetError()
    {
        // Only the IP error should appear; comparing with a broken IP would be noise.
        Assert.Equal(new[] { "VAL-004" }, Codes(Valid with { IpAddress = "x" }));
    }

    // ---------- DNS ----------

    [Fact]
    public void InvalidDns1_IsVal010()
    {
        Assert.Contains("VAL-010", Codes(Valid with { Dns1 = "8.8.8" }));
    }

    [Fact]
    public void InvalidDns2_IsVal011()
    {
        Assert.Contains("VAL-011", Codes(Valid with { Dns2 = "0.0.0.0" }));
    }

    [Fact]
    public void Dns2WithoutDns1_IsVal012()
    {
        Assert.Equal(new[] { "VAL-012" }, Codes(Valid with { Dns1 = "", Dns2 = "1.1.1.1" }));
    }

    [Fact]
    public void NoDnsAtAll_IsValid()
    {
        Assert.Empty(Codes(Valid with { Dns1 = null, Dns2 = null }));
    }

    // ---------- VLAN ----------

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4094)]
    public void VlanInRange_IsValid(int vlan)
    {
        Assert.Empty(Codes(Valid with { VlanId = vlan }));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4095)]
    public void VlanOutOfRange_IsVal013(int vlan)
    {
        Assert.Contains("VAL-013", Codes(Valid with { VlanId = vlan }));
    }

    // ---------- ping targets ----------

    [Theory]
    [InlineData("10.44.77.300")]
    [InlineData("bad host")]
    [InlineData("")]
    public void InvalidPingTarget_IsVal014(string target)
    {
        Assert.Contains("VAL-014", Codes(Valid with { PingTargets = [target] }));
    }

    // ---------- multiple errors ----------

    [Fact]
    public void ReportsAllErrorsAtOnce_WithFieldNames()
    {
        var broken = new NetworkTemplate { Name = "", IpAddress = "x", Dns2 = "1.1.1.1", VlanId = 5000 };

        IReadOnlyList<ValidationError> errors = _validator.Validate(broken);

        Assert.Equal(
            new[] { "Name", "IpAddress", "Dns2", "VlanId" },
            errors.Select(e => e.Field).ToArray());
    }
}
