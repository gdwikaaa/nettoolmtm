using NetSwitch.Common.Net;
using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Shell;

namespace NetSwitch.IpConfig;

/// <summary>
/// Backup implementation using netsh (as in the old .bat scripts).
/// netsh gets the interface INDEX as "name", so special characters in the adapter name never reach it.
/// </summary>
public sealed class NetshIpConfigService : IIpConfigService
{
    // netsh reports errors as text + exit code, not as PowerShell errors → turn them into a real error.
    private const string InvokeNetshFunction = """
        function Invoke-Netsh {
            $output = & "$env:SystemRoot\System32\netsh.exe" @args
            if ($LASTEXITCODE -ne 0) { throw "netsh: $((($output -join ' ') -replace '\s+', ' ').Trim())" }
        }

        """;

    private readonly IPowerShellRunner _runner;
    private readonly IAppLogger _logger;

    public NetshIpConfigService(IPowerShellRunner runner, IAppLogger logger)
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
            $"Set IP {ip}/{prefixLength} GW {gateway ?? "-"} (netsh)", ErrorCodes.Net.SetIpFailed, ct).ConfigureAwait(false);
    }

    public async Task<Result<bool>> SetDhcpAsync(string alias, CancellationToken ct = default)
    {
        Result<bool> dhcp = await IpConfigScript.RunAsync(_runner, _logger, BuildDhcpScript(alias), alias,
            "Set DHCP (netsh)", ErrorCodes.Net.SetIpFailed, ct).ConfigureAwait(false);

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
            $"Set DNS {description} (netsh)", ErrorCodes.Net.SetDnsFailed, ct).ConfigureAwait(false);
    }

    public static string BuildStaticScript(string alias, string ip, int prefixLength, string? gateway) =>
        Begin(alias)
        + "Invoke-Netsh interface ipv4 set address \"name=$i\" 'source=static' "
        + $"{Argument("address", ip)} {Argument("mask", IpHelper.PrefixToMask(prefixLength))} {Argument("gateway", gateway ?? "none")}";

    // netsh fails with "DHCP is already enabled" when nothing changes, so check first.
    public static string BuildDhcpScript(string alias) =>
        Begin(alias)
        + "if ([string](Get-NetIPInterface -InterfaceIndex $i -AddressFamily IPv4).Dhcp -ne 'Enabled') {\n"
        + "Invoke-Netsh interface ipv4 set address \"name=$i\" 'source=dhcp'\n}";

    public static string BuildDnsScript(string alias, IReadOnlyList<string> servers)
    {
        if (servers.Count == 0)
        {
            return Begin(alias) + "Invoke-Netsh interface ipv4 set dnsservers \"name=$i\" 'source=dhcp'";
        }

        // validate=no: otherwise netsh contacts the DNS server first, which is slow or fails when offline.
        string script = Begin(alias)
            + $"Invoke-Netsh interface ipv4 set dnsservers \"name=$i\" 'source=static' {Argument("address", servers[0])} 'validate=no'";
        for (int n = 1; n < servers.Count; n++)
        {
            script += $"\nInvoke-Netsh interface ipv4 add dnsservers \"name=$i\" {Argument("address", servers[n])} 'index={n + 1}' 'validate=no'";
        }

        return script;
    }

    private static string Begin(string alias) => InvokeNetshFunction + IpConfigScript.FindAdapter(alias);

    private static string Argument(string name, string value) => PowerShellEscape.Quote($"{name}={value}");
}
