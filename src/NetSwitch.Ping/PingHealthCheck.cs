using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Ping;

/// <summary>Diagnostics: does ping to 127.0.0.1 (this PC itself) work? If not, ICMP is blocked locally.</summary>
public sealed class PingHealthCheck : IHealthCheck
{
    private readonly IPingService _ping;

    public PingHealthCheck(IPingService ping)
    {
        _ping = ping;
    }

    public string ModuleName => LogTags.Ping;

    public async Task<HealthResult> CheckAsync(CancellationToken ct = default)
    {
        PingResult result = await _ping.PingOnceAsync("127.0.0.1", 1000, ct).ConfigureAwait(false);

        return result.Status == PingStatus.Success
            ? new HealthResult(ModuleName, HealthStatus.Ok, $"Ping 127.0.0.1 OK ({result.RoundtripMs} ms).")
            : new HealthResult(ModuleName, HealthStatus.Error, $"Ping 127.0.0.1 gagal: {result.Status}.", result.ErrorMessage);
    }
}
