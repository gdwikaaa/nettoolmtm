using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using NetSwitch.Common.Net;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

// "Ping" is also the name of our namespace (NetSwitch.Ping), so give the .NET class a clear alias.
using IcmpPing = System.Net.NetworkInformation.Ping;

namespace NetSwitch.Ping;

/// <summary>
/// ICMP ping with the built-in .NET Ping class (not ping.exe → no text parsing, works in any Windows language).
/// Does not need admin rights and changes nothing, so it is safe to use at any time.
/// </summary>
public sealed class PingService : IPingService
{
    private readonly IAppLogger _logger;
    private readonly byte[] _buffer;
    private readonly int _ttl;

    /// <param name="bufferSize">Payload size in bytes (ping.exe default: 32).</param>
    /// <param name="ttl">Time-to-live (Windows default: 128).</param>
    public PingService(IAppLogger logger, int bufferSize = 32, int ttl = 128)
    {
        _logger = logger;
        _ttl = ttl;

        // Same payload as ping.exe: "abcdefghijklmnopqrstuvwabcdefghi"
        _buffer = new byte[bufferSize];
        for (int i = 0; i < _buffer.Length; i++)
        {
            _buffer[i] = (byte)('a' + i % 23);
        }
    }

    public async Task<PingResult> PingOnceAsync(string host, int timeoutMs = 1000, CancellationToken ct = default)
    {
        string target = host?.Trim() ?? "";
        DateTime sentAt = DateTime.Now;

        if (!IpHelper.IsValidHost(target))
        {
            _logger.Warn(LogTags.Ping, $"[{ErrorCodes.Ping.InvalidHost}] Invalid host '{host}'");
            return ErrorResult(target, sentAt, $"[{ErrorCodes.Ping.InvalidHost}] '{host}' bukan IP atau hostname yang valid.");
        }

        // `using`: the Ping object holds OS resources; release them after this one ping.
        using var ping = new IcmpPing();
        try
        {
            PingReply reply = await ping.SendPingAsync(
                target, TimeSpan.FromMilliseconds(timeoutMs), _buffer, new PingOptions(_ttl, dontFragment: false), ct)
                .ConfigureAwait(false);

            return FromReply(target, reply, sentAt);
        }
        catch (PingException ex) when (ex.InnerException is SocketException)
        {
            return ErrorResult(target, sentAt, $"[{ErrorCodes.Ping.HostNotFound}] Host '{target}' tidak ditemukan (DNS).");
        }
        catch (PingException ex)
        {
            return ErrorResult(target, sentAt, ex.GetBaseException().Message);
        }
        catch (OperationCanceledException)
        {
            return ErrorResult(target, sentAt, "Dibatalkan.");
        }
    }

    // `async IAsyncEnumerable` + `yield return`: hands out one result at a time while the loop keeps running.
    // [EnumeratorCancellation] lets `await foreach (... .WithCancellation(token))` reach this ct as well.
    public async IAsyncEnumerable<PingResult> PingContinuousAsync(
        string host, int intervalMs = 1000, int timeoutMs = 1000, [EnumeratorCancellation] CancellationToken ct = default)
    {
        _logger.Info(LogTags.Ping, $"Continuous ping '{host}' started (interval {intervalMs} ms, timeout {timeoutMs} ms)");
        int count = 0;

        try
        {
            while (!ct.IsCancellationRequested)
            {
                var stopwatch = Stopwatch.StartNew();
                PingResult result = await PingOnceAsync(host, timeoutMs, ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested)
                {
                    yield break;
                }

                count++;
                yield return result;

                // Wait for the rest of the interval (a 1 s timeout already used up the interval).
                if (!await DelayAsync(intervalMs - stopwatch.ElapsedMilliseconds, ct).ConfigureAwait(false))
                {
                    yield break;
                }
            }
        }
        finally
        {
            // Runs on Stop, on break in the caller, and on cancel.
            _logger.Info(LogTags.Ping, $"Continuous ping '{host}' stopped after {count} ping(s)");
        }
    }

    public async Task<IReadOnlyList<PingResult>> PingManyAsync(IEnumerable<string> hosts, int timeoutMs = 1000, CancellationToken ct = default)
    {
        // Start all pings first, then wait for all of them together → total time ≈ slowest host, not the sum.
        Task<PingResult>[] pings = hosts.Select(host => PingOnceAsync(host, timeoutMs, ct)).ToArray();
        PingResult[] results = await Task.WhenAll(pings).ConfigureAwait(false);

        foreach (PingResult result in results)
        {
            _logger.Info(LogTags.Ping, $"{result.Host}: {result.Status}{(result.RoundtripMs is long ms ? $" {ms} ms" : "")}{(result.ErrorMessage is null ? "" : $" ({result.ErrorMessage})")}");
        }

        return results;
    }

    private static PingResult FromReply(string host, PingReply reply, DateTime sentAt)
    {
        PingStatus status = reply.Status switch
        {
            IPStatus.Success => PingStatus.Success,
            IPStatus.TimedOut => PingStatus.TimedOut,
            IPStatus.DestinationHostUnreachable
                or IPStatus.DestinationNetworkUnreachable
                or IPStatus.DestinationUnreachable
                or IPStatus.DestinationProtocolUnreachable
                or IPStatus.DestinationPortUnreachable => PingStatus.Unreachable,
            _ => PingStatus.Error,
        };

        string? replyAddress = reply.Address is null || reply.Address.Equals(IPAddress.Any) ? null : reply.Address.ToString();

        return new PingResult
        {
            Host = host,
            Status = status,
            RoundtripMs = status == PingStatus.Success ? reply.RoundtripTime : null,
            Ttl = status == PingStatus.Success ? reply.Options?.Ttl : null,
            ReplyAddress = replyAddress,
            Timestamp = sentAt,
            ErrorMessage = status == PingStatus.Error ? reply.Status.ToString() : null,
        };
    }

    private static PingResult ErrorResult(string host, DateTime sentAt, string message) => new()
    {
        Host = host,
        Status = PingStatus.Error,
        Timestamp = sentAt,
        ErrorMessage = message,
    };

    /// <summary>Waits; returns false when cancelled (instead of throwing).</summary>
    private static async Task<bool> DelayAsync(long milliseconds, CancellationToken ct)
    {
        if (milliseconds > 0)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(milliseconds), ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        return !ct.IsCancellationRequested;
    }
}
