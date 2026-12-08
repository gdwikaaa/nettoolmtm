using NetSwitch.Core.Models;

namespace NetSwitch.Adapters.Tests;

public class AdapterSelectorTests
{
    private static AdapterInfo Adapter(string alias, AdapterStatus status, bool physical = true, bool wireless = false) =>
        new() { Alias = alias, Status = status, IsPhysical = physical, IsWireless = wireless };

    private static readonly AdapterInfo WifiUp = Adapter("Wi-Fi", AdapterStatus.Up, wireless: true);
    private static readonly AdapterInfo EthernetDown = Adapter("Ethernet", AdapterStatus.Disconnected);
    private static readonly AdapterInfo Ethernet2Up = Adapter("Ethernet 2", AdapterStatus.Up);
    private static readonly AdapterInfo VirtualUp = Adapter("vEthernet", AdapterStatus.Up, physical: false);

    [Fact]
    public void EmptyList_ReturnsNull()
    {
        Assert.Null(AdapterSelector.PickDefault([], "Ethernet"));
    }

    [Fact]
    public void LastUsedAdapter_WinsEvenIfDown()
    {
        Assert.Same(EthernetDown, AdapterSelector.PickDefault([Ethernet2Up, EthernetDown], "ethernet"));
    }

    [Fact]
    public void LastUsedMissing_PicksWiredUp()
    {
        Assert.Same(Ethernet2Up, AdapterSelector.PickDefault([WifiUp, EthernetDown, Ethernet2Up], "USB LAN"));
    }

    [Fact]
    public void NoWiredUp_PicksAnyWired_NotWifi()
    {
        Assert.Same(EthernetDown, AdapterSelector.PickDefault([WifiUp, VirtualUp, EthernetDown], null));
    }

    [Fact]
    public void NoWiredAtAll_PicksFirst()
    {
        Assert.Same(WifiUp, AdapterSelector.PickDefault([WifiUp, VirtualUp], null));
    }
}
