using NetSwitch.Common.Net;

namespace NetSwitch.Common.Tests;

public class IpHelperTests
{
    [Theory]
    [InlineData("192.168.1.10", 0xC0A8010Au)]
    [InlineData("0.0.0.0", 0u)]
    [InlineData("255.255.255.255", 0xFFFFFFFFu)]
    [InlineData("10.44.77.200", 0x0A2C4DC8u)]
    public void TryParseIPv4_ValidAddress_ReturnsNumber(string text, uint expected)
    {
        Assert.True(IpHelper.TryParseIPv4(text, out uint value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("10.1")]           // IPAddress.TryParse would accept this
    [InlineData("1")]
    [InlineData("192.168.1")]
    [InlineData("192.168.1.1.1")]
    [InlineData("192.168.1.256")]
    [InlineData("192.168.01.1")]   // leading zero
    [InlineData("192.168.1.")]
    [InlineData(" 192.168.1.1")]
    [InlineData("192.168.1.a")]
    [InlineData("1234.1.1.1")]
    public void TryParseIPv4_InvalidAddress_ReturnsFalse(string? text)
    {
        Assert.False(IpHelper.TryParseIPv4(text, out _));
    }

    [Theory]
    [InlineData(0, "0.0.0.0")]
    [InlineData(1, "128.0.0.0")]
    [InlineData(8, "255.0.0.0")]
    [InlineData(23, "255.255.254.0")]
    [InlineData(24, "255.255.255.0")]
    [InlineData(30, "255.255.255.252")]
    [InlineData(32, "255.255.255.255")]
    public void PrefixToMask_ReturnsDottedMask(int prefix, string expected)
    {
        Assert.Equal(expected, IpHelper.PrefixToMask(prefix));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(33)]
    public void PrefixToMask_OutOfRange_Throws(int prefix)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IpHelper.PrefixToMask(prefix));
    }

    [Theory]
    [InlineData("255.255.255.0", 24)]
    [InlineData("255.255.254.0", 23)]
    [InlineData("255.255.255.255", 32)]
    [InlineData("0.0.0.0", 0)]
    public void TryMaskToPrefix_ValidMask_ReturnsPrefix(string mask, int expected)
    {
        Assert.True(IpHelper.TryMaskToPrefix(mask, out int prefix));
        Assert.Equal(expected, prefix);
    }

    [Theory]
    [InlineData("255.0.255.0")]    // not contiguous
    [InlineData("255.255.255.1")]
    [InlineData("0.255.255.255")]
    [InlineData("abc")]
    public void TryMaskToPrefix_InvalidMask_ReturnsFalse(string mask)
    {
        Assert.False(IpHelper.TryMaskToPrefix(mask, out _));
    }

    [Theory]
    [InlineData("192.168.1.10", "192.168.1.1", 24, true)]
    [InlineData("192.168.1.10", "192.168.2.1", 24, false)]
    [InlineData("192.168.1.10", "192.168.0.1", 23, true)]
    [InlineData("10.0.0.1", "10.255.255.254", 8, true)]
    [InlineData("10.0.0.1", "not-an-ip", 8, false)]
    public void IsSameSubnet_ComparesNetworkPart(string a, string b, int prefix, bool expected)
    {
        Assert.Equal(expected, IpHelper.IsSameSubnet(a, b, prefix));
    }

    [Theory]
    [InlineData("192.168.1.0", 24, true)]    // network
    [InlineData("192.168.1.255", 24, true)]  // broadcast
    [InlineData("192.168.1.1", 24, false)]
    [InlineData("192.168.1.0", 31, false)]   // /31 point-to-point: both addresses usable
    [InlineData("192.168.1.5", 32, false)]
    public void IsNetworkOrBroadcast(string ip, int prefix, bool expected)
    {
        IpHelper.TryParseIPv4(ip, out uint address);
        Assert.Equal(expected, IpHelper.IsNetworkOrBroadcast(address, prefix));
    }

    [Theory]
    [InlineData("192.168.1.1", true)]
    [InlineData("0.1.2.3", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("255.255.255.255", false)]
    public void IsUsableHost(string ip, bool expected)
    {
        IpHelper.TryParseIPv4(ip, out uint address);
        Assert.Equal(expected, IpHelper.IsUsableHost(address));
    }

    [Theory]
    [InlineData("10.44.77.200", true)]
    [InlineData("router.local", true)]
    [InlineData("google.com", true)]
    [InlineData("my-switch", true)]
    [InlineData("10.44.77.300", false)]  // digits only → must be a valid IPv4
    [InlineData("-bad.host", false)]
    [InlineData("bad_host", false)]
    [InlineData("has space", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidHost(string? host, bool expected)
    {
        Assert.Equal(expected, IpHelper.IsValidHost(host));
    }
}
