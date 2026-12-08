using NetSwitch.Common.Net;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Ping;

namespace NetSwitch.App.Controllers;

/// <summary>
/// Logic behind PingForm: start/stop, statistics, display text.
/// One controller per Ping window, so several windows can ping different hosts at once.
/// </summary>
public sealed class PingController
{
    public const int IntervalMs = 1000;

    private readonly IPingService _pingService;
    private readonly IAppLogger _logger;
    private CancellationTokenSource? _cts;

    public PingController(IPingService pingService, IAppLogger logger)
    {
        _pingService = pingService;
        _logger = logger;
    }

    public PingStatistics Statistics { get; private set; } = new();

    public bool IsRunning => _cts is not null;

    /// <summary>Returns an error text for the user, or null when the host is fine.</summary>
    public static string? ValidateHost(string host) =>
        IpHelper.IsValidHost(host.Trim())
            ? null
            : $"[{ErrorCodes.Ping.InvalidHost}] '{host}' bukan IP atau hostname yang valid.";

    /// <summary>
    /// Pings until `count` results (or forever when continuous) or until Stop().
    /// Every result is handed to `progress`; Progress&lt;T&gt; delivers it on the UI thread.
    /// </summary>
    public async Task RunAsync(string host, bool continuous, int count, int timeoutMs, IProgress<PingResult> progress)
    {
        if (IsRunning)
        {
            return;
        }

        host = host.Trim();
        _cts = new CancellationTokenSource();
        Statistics = new PingStatistics();
        _logger.Info(LogTags.Ping, $"Ping '{host}' started from window ({(continuous ? "continuous" : $"{count}x")}, timeout {timeoutMs} ms)");

        try
        {
            // `await foreach`: take results one by one as the service produces them.
            await foreach (PingResult result in _pingService.PingContinuousAsync(host, IntervalMs, timeoutMs, _cts.Token))
            {
                Statistics.Add(result);
                progress.Report(result);

                if (!continuous && Statistics.Sent >= count)
                {
                    break;
                }
            }
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            _logger.Info(LogTags.Ping, $"Ping '{host}' summary: {Statistics.Format()}");
        }
    }

    public void Stop() => _cts?.Cancel();

    // ---------- display text ----------

    public static string FormatStatus(PingResult result) => result.Status switch
    {
        PingStatus.Success => "Balasan",
        PingStatus.TimedOut => "Request timed out",
        PingStatus.Unreachable => "Tidak terjangkau",
        _ => $"Error: {result.ErrorMessage}",
    };

    public static string FormatRoundtrip(PingResult result) => result.RoundtripMs switch
    {
        null => "",
        0 => "<1 ms",
        long ms => $"{ms} ms",
    };
}
