using System.Diagnostics;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Ping.Tests;

/// <summary>Real pings to 127.0.0.1 (this PC) — always available, changes nothing.</summary>
public class PingServiceTests
{
    private readonly PingService _service = new(NullAppLogger.Instance);

    [Fact]
    public async Task PingOnce_Localhost_Succeeds()
    {
        PingResult result = await _service.PingOnceAsync("127.0.0.1");

        Assert.Equal(PingStatus.Success, result.Status);
        Assert.NotNull(result.RoundtripMs);
        Assert.NotNull(result.Ttl);
        Assert.Equal("127.0.0.1", result.Host);
    }

    [Theory]
    [InlineData("10.44.77.300")]
    [InlineData("bad host")]
    [InlineData("")]
    public async Task PingOnce_InvalidHost_IsErrorWithPing001(string host)
    {
        PingResult result = await _service.PingOnceAsync(host);

        Assert.Equal(PingStatus.Error, result.Status);
        Assert.StartsWith("[PING-001]", result.ErrorMessage);
    }

    [Fact]
    public async Task PingOnce_UnknownHostname_IsErrorWithPing002()
    {
        // ".invalid" is reserved and never resolves.
        PingResult result = await _service.PingOnceAsync("netswitch-test.invalid");

        Assert.Equal(PingStatus.Error, result.Status);
        Assert.StartsWith("[PING-002]", result.ErrorMessage);
    }

    [Fact]
    public async Task PingOnce_UnusedAddress_IsNotSuccess()
    {
        // 192.0.2.x is reserved for documentation and never answers.
        PingResult result = await _service.PingOnceAsync("192.0.2.123", timeoutMs: 500);

        Assert.NotEqual(PingStatus.Success, result.Status);
    }

    [Fact]
    public async Task PingContinuous_YieldsUntilCallerStops()
    {
        var results = new List<PingResult>();

        await foreach (PingResult result in _service.PingContinuousAsync("127.0.0.1", intervalMs: 100))
        {
            results.Add(result);
            if (results.Count == 3)
            {
                break;
            }
        }

        Assert.Equal(3, results.Count);
        Assert.All(results, r => Assert.Equal(PingStatus.Success, r.Status));
    }

    [Fact]
    public async Task PingContinuous_Cancel_StopsQuickly()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
        var stopwatch = Stopwatch.StartNew();
        int count = 0;

        await foreach (PingResult _ in _service.PingContinuousAsync("127.0.0.1", intervalMs: 1000, ct: cts.Token))
        {
            count++;
        }

        // Pings at ~0 s and ~1 s, then cancel at 1.5 s ends the loop without waiting for the next ping.
        Assert.InRange(count, 1, 3);
        Assert.True(stopwatch.ElapsedMilliseconds < 2500, $"took {stopwatch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public async Task PingMany_RunsInParallel()
    {
        var stopwatch = Stopwatch.StartNew();

        IReadOnlyList<PingResult> results = await _service.PingManyAsync(
            ["127.0.0.1", "192.0.2.1", "192.0.2.2"], timeoutMs: 1000);

        Assert.Equal(3, results.Count);
        Assert.Equal(PingStatus.Success, results[0].Status);
        // Two 1 s timeouts in parallel ≈ 1 s, not 2 s.
        Assert.True(stopwatch.ElapsedMilliseconds < 1900, $"took {stopwatch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public async Task HealthCheck_IsOk()
    {
        HealthResult result = await new PingHealthCheck(_service).CheckAsync();

        Assert.Equal(HealthStatus.Ok, result.Status);
        Assert.Equal("PING", result.ModuleName);
    }
}
