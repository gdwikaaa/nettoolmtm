using System.Text.Json;
using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;
using NetSwitch.Shell;

namespace NetSwitch.Adapters;

/// <summary>
/// Reads all adapters + their IPv4 config with ONE PowerShell call
/// (each powershell.exe start costs ~0.5 s, so one call is much faster than one per adapter).
/// </summary>
public sealed class AdapterService : IAdapterService
{
    private const string PhysicalPlaceholder = "__PHYSICAL_FILTER__";

    // DNS is "automatic" when the NameServer registry value of the interface is empty.
    private const string ScriptTemplate = """
        $physical = @(Get-NetAdapter -Physical | ForEach-Object { $_.ifIndex })
        $items = foreach ($a in @(Get-NetAdapter __PHYSICAL_FILTER__)) {
            $i = $a.ifIndex
            $ipIf = Get-NetIPInterface -InterfaceIndex $i -AddressFamily IPv4 -ErrorAction SilentlyContinue
            $ip = Get-NetIPAddress -InterfaceIndex $i -AddressFamily IPv4 -ErrorAction SilentlyContinue |
                Sort-Object { $_.PrefixOrigin -eq 'WellKnown' } | Select-Object -First 1
            $gw = Get-NetRoute -InterfaceIndex $i -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue |
                Sort-Object RouteMetric | Select-Object -First 1
            $dns = Get-DnsClientServerAddress -InterfaceIndex $i -AddressFamily IPv4 -ErrorAction SilentlyContinue
            $ns = (Get-ItemProperty -Path "HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\$($a.InterfaceGuid)" -ErrorAction SilentlyContinue).NameServer
            [pscustomobject]@{
                Alias          = $a.Name
                Description    = $a.InterfaceDescription
                InterfaceIndex = [int]$i
                MacAddress     = $a.MacAddress
                Status         = [string]$a.Status
                IsPhysical     = ($physical -contains $i)
                IsWireless     = ([string]$a.PhysicalMediaType -match '802\.11')
                LinkSpeed      = [string]$a.LinkSpeed
                IsDhcp         = ([string]$ipIf.Dhcp -eq 'Enabled')
                IpAddress      = $ip.IPAddress
                PrefixLength   = [int]$ip.PrefixLength
                Gateway        = $gw.NextHop
                IsDnsAutomatic = [string]::IsNullOrWhiteSpace($ns)
                DnsServers     = @($dns.ServerAddresses)
            }
        }
        ConvertTo-Json -InputObject @($items) -Depth 3 -Compress
        """;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly IPowerShellRunner _runner;
    private readonly IAppLogger _logger;

    public AdapterService(IPowerShellRunner runner, IAppLogger logger)
    {
        _runner = runner;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<AdapterInfo>>> GetAdaptersAsync(bool physicalOnly = true, CancellationToken ct = default)
    {
        Result<PowerShellResult> run = await _runner.RunAsync(BuildScript(physicalOnly), ct: ct).ConfigureAwait(false);
        if (!run.Ok)
        {
            _logger.Error(LogTags.Adapters, $"Reading adapters failed: {run.Error}");
            return Result<IReadOnlyList<AdapterInfo>>.Failure(run.Error!);
        }

        Result<IReadOnlyList<AdapterInfo>> parsed = ParseAdapters(run.Value!.StdOut);
        if (parsed.Ok)
        {
            IReadOnlyList<AdapterInfo> list = parsed.Value!;
            _logger.Info(LogTags.Adapters,
                $"Found {list.Count} adapter(s) (physicalOnly={physicalOnly}): {string.Join(", ", list.Select(a => $"'{a.Alias}' {a.Status}"))}");
        }
        else
        {
            _logger.Error(LogTags.Adapters, $"{parsed.Error} | {parsed.Error!.Detail}");
        }

        return parsed;
    }

    /// <summary>The script is fixed text; only the "-Physical" switch changes (never user input).</summary>
    public static string BuildScript(bool physicalOnly) =>
        ScriptTemplate.Replace(PhysicalPlaceholder, physicalOnly ? "-Physical" : "");

    /// <summary>Turns the JSON from the script into AdapterInfo records, physical + Up adapters first.</summary>
    public static Result<IReadOnlyList<AdapterInfo>> ParseAdapters(string json)
    {
        List<AdapterDto>? dtos;
        try
        {
            dtos = JsonSerializer.Deserialize<List<AdapterDto>>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            return Result<IReadOnlyList<AdapterInfo>>.Failure(ErrorCodes.Adp.OutputUnreadable,
                "Data adapter dari PowerShell tidak bisa dibaca.", $"{ex.Message} | output: {Shorten(json)}");
        }

        if (dtos is null)
        {
            return Result<IReadOnlyList<AdapterInfo>>.Failure(ErrorCodes.Adp.OutputUnreadable,
                "Data adapter dari PowerShell kosong.", $"output: {Shorten(json)}");
        }

        List<AdapterInfo> adapters = dtos
            .Select(ToAdapterInfo)
            .OrderByDescending(a => a.IsPhysical)
            .ThenByDescending(a => a.Status == AdapterStatus.Up)
            .ThenBy(a => a.Alias, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result<IReadOnlyList<AdapterInfo>>.Success(adapters);
    }

    private static AdapterInfo ToAdapterInfo(AdapterDto dto) => new()
    {
        Alias = dto.Alias ?? "",
        Description = dto.Description ?? "",
        InterfaceIndex = dto.InterfaceIndex,
        MacAddress = dto.MacAddress ?? "",
        Status = ParseStatus(dto.Status),
        IsPhysical = dto.IsPhysical,
        IsWireless = dto.IsWireless,
        LinkSpeed = string.IsNullOrWhiteSpace(dto.LinkSpeed) ? null : dto.LinkSpeed,
        IsDhcp = dto.IsDhcp,
        IpAddress = string.IsNullOrWhiteSpace(dto.IpAddress) ? null : dto.IpAddress,
        PrefixLength = dto.PrefixLength,
        Gateway = string.IsNullOrWhiteSpace(dto.Gateway) || dto.Gateway == "0.0.0.0" ? null : dto.Gateway,
        IsDnsAutomatic = dto.IsDnsAutomatic,
        DnsServers = dto.DnsServers ?? [],
        VlanId = null, // read by NetSwitch.Vlan (M5)
    };

    private static AdapterStatus ParseStatus(string? status) => status switch
    {
        "Up" => AdapterStatus.Up,
        "Disconnected" => AdapterStatus.Disconnected,
        "Disabled" => AdapterStatus.Disabled,
        _ => AdapterStatus.Unknown,
    };

    private static string Shorten(string text) => text.Length <= 300 ? text : text[..300] + "…";

    // Shape of one JSON object printed by the script. Everything nullable: PowerShell may print null.
    private sealed class AdapterDto
    {
        public string? Alias { get; set; }
        public string? Description { get; set; }
        public int InterfaceIndex { get; set; }
        public string? MacAddress { get; set; }
        public string? Status { get; set; }
        public bool IsPhysical { get; set; }
        public bool IsWireless { get; set; }
        public string? LinkSpeed { get; set; }
        public bool IsDhcp { get; set; }
        public string? IpAddress { get; set; }
        public int PrefixLength { get; set; }
        public string? Gateway { get; set; }
        public bool IsDnsAutomatic { get; set; }
        public List<string>? DnsServers { get; set; }
    }
}
