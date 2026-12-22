using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Shell;

namespace NetSwitch.IpConfig;

/// <summary>Main implementation, using the NetTCPIP / DnsClient cmdlets.</summary>
public sealed class IpConfigService : IIpConfigService
{
    // Active = now, Persistent = after reboot. Both must be cleaned: with the cable unplugged an old
    // gateway may exist only in the persistent store, and New-NetIPAddress then fails.
    // "Nothing to remove" is not a problem, hence SilentlyContinue.
    private const string RemoveDefaultRoutes = """
        Remove-NetRoute -InterfaceIndex $i -DestinationPrefix '0.0.0.0/0' -Confirm:$false -ErrorAction SilentlyContinue
        Remove-NetRoute -InterfaceIndex $i -DestinationPrefix '0.0.0.0/0' -PolicyStore PersistentStore -Confirm:$false -ErrorAction SilentlyContinue

        """;

    private readonly IPowerShellRunner _runner;
    private readonly IAppLogger _logger;

    public IpConfigService(IPowerShellRunner runner, IAppLogger logger)
    {
        _runner = runner;
        _logger = logger;
    }

    public async Task<Result<bool>> SetStaticAsync(string alias, string ip, int prefixLength, string? gateway, CancellationToken ct = default)
    {
        gateway = IpConfigInput.NullIfBlank(gateway);
        if (IpConfigInput.CheckStatic(ip, prefixLength, gateway) is { } error)
        {
            return Result<bool>.Failure(error);
        }

        return await IpConfigScript.RunAsync(_runner, _logger, BuildStaticScript(alias, ip, prefixLength, gateway), alias,
            $"Set IP {ip}/{prefixLength} GW {gateway ?? "-"}", ErrorCodes.Net.SetIpFailed, ct).ConfigureAwait(false);
    }

    public async Task<Result<bool>> SetDhcpAsync(string alias, CancellationToken ct = default)
    {
        Result<bool> dhcp = await IpConfigScript.RunAsync(_runner, _logger, BuildDhcpScript(alias), alias,
            "Set DHCP", ErrorCodes.Net.SetIpFailed, ct).ConfigureAwait(false);

        return dhcp.Ok ? await SetDnsAsync(alias, null, null, ct).ConfigureAwait(false) : dhcp;
    }

    public async Task<Result<bool>> SetDnsAsync(string alias, string? dns1, string? dns2, CancellationToken ct = default)
    {
        Result<IReadOnlyList<string>> servers = IpConfigInput.CheckDns(dns1, dns2);
        if (!servers.Ok)
        {
            return Result<bool>.Failure(servers.Error!);
        }

        string description = servers.Value!.Count == 0 ? "otomatis" : string.Join(", ", servers.Value);
        return await IpConfigScript.RunAsync(_runner, _logger, BuildDnsScript(alias, servers.Value), alias,
            $"Set DNS {description}", ErrorCodes.Net.SetDnsFailed, ct).ConfigureAwait(false);
    }

    public static string BuildStaticScript(string alias, string ip, int prefixLength, string? gateway)
    {
        string gatewayArgument = gateway is null ? "" : $" -DefaultGateway {PowerShellEscape.Quote(gateway)}";

        return IpConfigScript.FindAdapter(alias)
            + """
              Set-NetIPInterface -InterfaceIndex $i -AddressFamily IPv4 -Dhcp Disabled
              Remove-NetIPAddress -InterfaceIndex $i -AddressFamily IPv4 -Confirm:$false -ErrorAction SilentlyContinue
              Remove-NetIPAddress -InterfaceIndex $i -AddressFamily IPv4 -PolicyStore PersistentStore -Confirm:$false -ErrorAction SilentlyContinue

              """
            + RemoveDefaultRoutes
            + $"New-NetIPAddress -InterfaceIndex $i -AddressFamily IPv4 -IPAddress {PowerShellEscape.Quote(ip)} -PrefixLength {prefixLength}{gatewayArgument} | Out-Null";
    }

    /// <summary>
    /// Switching to DHCP does not remove a static gateway, so it is removed first.
    /// When DHCP is already on nothing is touched: the current gateway came from DHCP and would not
    /// come back until the lease is renewed.
    /// </summary>
    public static string BuildDhcpScript(string alias) =>
        IpConfigScript.FindAdapter(alias)
        + "if ([string](Get-NetIPInterface -InterfaceIndex $i -AddressFamily IPv4).Dhcp -ne 'Enabled') {\n"
        + RemoveDefaultRoutes
        + "Set-NetIPInterface -InterfaceIndex $i -AddressFamily IPv4 -Dhcp Enabled\n}";

    public static string BuildDnsScript(string alias, IReadOnlyList<string> servers) =>
        IpConfigScript.FindAdapter(alias)
        + (servers.Count == 0
            ? "Set-DnsClientServerAddress -InterfaceIndex $i -ResetServerAddresses"
            : $"Set-DnsClientServerAddress -InterfaceIndex $i -ServerAddresses @({string.Join(", ", servers.Select(PowerShellEscape.Quote))})");
}
