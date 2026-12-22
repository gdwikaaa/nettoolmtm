using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Snapshot.Tests;

public sealed class SnapshotServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"netswitch-snap-{Guid.NewGuid():N}");
    private readonly SnapshotService _service;

    public SnapshotServiceTests() => _service = new SnapshotService(_directory, NullAppLogger.Instance);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static AdapterInfo Info(string alias, string ip) => new()
    {
        Alias = alias, IpAddress = ip, PrefixLength = 24, Gateway = "10.0.0.1", DnsServers = ["8.8.8.8", "1.1.1.1"], VlanId = 888, Status = AdapterStatus.Up,
    };

    [Fact]
    public async Task LoadLatest_ReturnsNewest_WithAllFields()
    {
        await _service.SaveAsync(Info("Ethernet", "10.0.0.2"));
        await Task.Delay(5);
        AdapterInfo newest = Info("Ethernet", "10.0.0.3");
        await _service.SaveAsync(newest);

        AdapterInfo loaded = (await _service.LoadLatestAsync("ethernet")).Value!;

        Assert.Equal(newest.DnsServers, loaded.DnsServers);
        Assert.Equal(newest, loaded with { DnsServers = newest.DnsServers });
    }

    [Fact]
    public async Task AdaptersWithSimilarNames_AreNotMixed()
    {
        await _service.SaveAsync(Info("A_B", "10.0.0.2"));
        await Task.Delay(5);
        await _service.SaveAsync(Info("A/B", "10.0.0.3"));  // same file prefix after replacing "/"
        await _service.SaveAsync(Info("A_B_2", "10.0.0.4")); // longer name, same start

        Assert.Equal("10.0.0.2", (await _service.LoadLatestAsync("A_B")).Value!.IpAddress);
        Assert.Equal("10.0.0.3", (await _service.LoadLatestAsync("A/B")).Value!.IpAddress);
        Assert.Equal("SNAP-001", (await _service.LoadLatestAsync("A")).Error?.Code);
    }

    [Fact]
    public async Task CorruptNewest_FallsBackToOlder()
    {
        await _service.SaveAsync(Info("Ethernet", "10.0.0.2"));
        await Task.Delay(5);
        string newest = (await _service.SaveAsync(Info("Ethernet", "10.0.0.3"))).Value!;
        File.WriteAllText(newest, "{ broken");

        Assert.Equal("10.0.0.2", (await _service.LoadLatestAsync("Ethernet")).Value!.IpAddress);
    }

    [Fact]
    public async Task OnlyNewest20AreKept_PerAdapter()
    {
        await _service.SaveAsync(Info("Wi-Fi", "10.0.0.99"));
        for (int i = 1; i <= 23; i++)
        {
            await _service.SaveAsync(Info("Ethernet", $"10.0.0.{i}"));
            await Task.Delay(2);
        }

        Assert.Equal(21, Directory.GetFiles(_directory).Length);
        Assert.Equal("10.0.0.23", (await _service.LoadLatestAsync("Ethernet")).Value!.IpAddress);
        Assert.True((await _service.LoadLatestAsync("Wi-Fi")).Ok);
    }

    [Fact]
    public async Task UnwritableFolder_IsSnap002_AndHealthError()
    {
        File.WriteAllText(_directory, "a file where the folder should be");
        try
        {
            Assert.Equal("SNAP-002", (await _service.SaveAsync(Info("Ethernet", "10.0.0.2"))).Error?.Code);
            Assert.Equal(HealthStatus.Error, (await new SnapshotHealthCheck(_directory).CheckAsync()).Status);
        }
        finally
        {
            File.Delete(_directory);
        }
    }

    [Fact]
    public async Task HealthCheck_WritableFolder_IsOk() =>
        Assert.Equal(HealthStatus.Ok, (await new SnapshotHealthCheck(_directory).CheckAsync()).Status);
}
