using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;

namespace NetSwitch.IpConfig;

/// <summary>
/// Tries the primary service; if Windows rejected the change (NET-001/NET-002), tries the backup.
/// Other errors (bad input, adapter not found, timeout, cancelled) are returned immediately,
/// because a second method would not help.
/// </summary>
public sealed class FallbackIpConfigService : IIpConfigService
{
    private readonly IIpConfigService _primary;
    private readonly IIpConfigService _backup;
    private readonly IAppLogger _logger;

    public FallbackIpConfigService(IIpConfigService primary, IIpConfigService backup, IAppLogger logger)
    {
        _primary = primary;
        _backup = backup;
        _logger = logger;
    }

    public Task<Result<bool>> SetStaticAsync(string alias, string ip, int prefixLength, string? gateway, CancellationToken ct = default) =>
        TryBothAsync(service => service.SetStaticAsync(alias, ip, prefixLength, gateway, ct));

    public Task<Result<bool>> SetDhcpAsync(string alias, CancellationToken ct = default) =>
        TryBothAsync(service => service.SetDhcpAsync(alias, ct));

    public Task<Result<bool>> SetDnsAsync(string alias, string? dns1, string? dns2, CancellationToken ct = default) =>
        TryBothAsync(service => service.SetDnsAsync(alias, dns1, dns2, ct));

    // Func<IIpConfigService, Task<...>> = "a method that takes a service and returns a task":
    // the same call can be run on the primary and on the backup.
    private async Task<Result<bool>> TryBothAsync(Func<IIpConfigService, Task<Result<bool>>> call)
    {
        Result<bool> first = await call(_primary).ConfigureAwait(false);
        if (first.Ok || first.Error!.Code is not (ErrorCodes.Net.SetIpFailed or ErrorCodes.Net.SetDnsFailed))
        {
            return first;
        }

        _logger.Warn(LogTags.IpConfig, "Primary method failed, trying netsh.");
        Result<bool> second = await call(_backup).ConfigureAwait(false);
        if (second.Ok)
        {
            return second;
        }

        // Show the first error (usually the clearest), keep both in the detail.
        return Result<bool>.Failure(first.Error with
        {
            Detail = $"{first.Error.Detail}\nFallback: {second.Error} | {second.Error!.Detail}",
        });
    }
}
