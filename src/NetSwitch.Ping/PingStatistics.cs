using NetSwitch.Core.Models;

namespace NetSwitch.Ping;

/// <summary>
/// Running statistics like the summary of ping.exe: sent / received / lost % and min / avg / max.
/// Only keeps totals (not every result), so memory stays flat during a 10-minute continuous ping.
/// </summary>
public sealed class PingStatistics
{
    private long _totalMs;

    public int Sent { get; private set; }
    public int Received { get; private set; }
    public int Lost => Sent - Received;
    public double LossPercent => Sent == 0 ? 0 : Lost * 100.0 / Sent;
    public long? MinMs { get; private set; }
    public long? MaxMs { get; private set; }
    public double? AverageMs => Received == 0 ? null : (double)_totalMs / Received;

    public void Add(PingResult result)
    {
        Sent++;
        if (result.Status != PingStatus.Success || result.RoundtripMs is not long rtt)
        {
            return;
        }

        Received++;
        _totalMs += rtt;
        MinMs = MinMs is null ? rtt : Math.Min(MinMs.Value, rtt);
        MaxMs = MaxMs is null ? rtt : Math.Max(MaxMs.Value, rtt);
    }

    /// <summary>e.g. "Terkirim 10 · Diterima 9 · Hilang 1 (10%) · Min 1 ms · Avg 2 ms · Max 5 ms"</summary>
    public string Format()
    {
        if (Sent == 0)
        {
            return "Belum ada ping.";
        }

        string text = $"Terkirim {Sent}  ·  Diterima {Received}  ·  Hilang {Lost} ({LossPercent:0}%)";
        if (Received > 0)
        {
            text += $"  ·  Min {Ms(MinMs!.Value)}  ·  Avg {Ms(AverageMs!.Value)}  ·  Max {Ms(MaxMs!.Value)}";
        }

        return text;
    }

    /// <summary>Same style as the table: below 1 ms is shown as "&lt;1 ms" (Windows reports those as 0).</summary>
    private static string Ms(double value) => value < 1 ? "<1 ms" : $"{value:0} ms";
}
