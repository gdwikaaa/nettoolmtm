using NetSwitch.Core.Models;

namespace NetSwitch.Ping.Tests;

public class PingStatisticsTests
{
    private static PingResult Ok(long ms) => new() { Host = "h", Status = PingStatus.Success, RoundtripMs = ms };
    private static PingResult Timeout() => new() { Host = "h", Status = PingStatus.TimedOut };

    [Fact]
    public void Empty_HasNoData()
    {
        var stats = new PingStatistics();

        Assert.Equal(0, stats.Sent);
        Assert.Null(stats.AverageMs);
        Assert.Equal("Belum ada ping.", stats.Format());
    }

    [Fact]
    public void MixedResults_CalculatesLikePingExe()
    {
        var stats = new PingStatistics();
        foreach (PingResult r in new[] { Ok(2), Ok(4), Timeout(), Ok(6) })
        {
            stats.Add(r);
        }

        Assert.Equal(4, stats.Sent);
        Assert.Equal(3, stats.Received);
        Assert.Equal(1, stats.Lost);
        Assert.Equal(25.0, stats.LossPercent);
        Assert.Equal(2, stats.MinMs);
        Assert.Equal(6, stats.MaxMs);
        Assert.Equal(4.0, stats.AverageMs);
    }

    [Fact]
    public void SubMillisecond_IsShownAsLessThanOne()
    {
        var stats = new PingStatistics();
        stats.Add(Ok(0));

        Assert.EndsWith("Min <1 ms  ·  Avg <1 ms  ·  Max <1 ms", stats.Format());
    }

    [Fact]
    public void AllLost_FormatHasNoMinMax()
    {
        var stats = new PingStatistics();
        stats.Add(Timeout());
        stats.Add(Timeout());

        Assert.Equal(100.0, stats.LossPercent);
        Assert.DoesNotContain("Min", stats.Format());
    }
}
