using NetSwitch.Core.Models;

namespace NetSwitch.Core.Interfaces;

// Contracts between modules. Modules only know these interfaces, never each other's classes.
// Implementations are wired together in NetSwitch.App/Program.cs only.

/// <summary>Reads network adapters and their current configuration. (NetSwitch.Adapters)</summary>
public interface IAdapterService
{
    Task<Result<IReadOnlyList<AdapterInfo>>> GetAdaptersAsync(bool physicalOnly = true, CancellationToken ct = default);
}

/// <summary>Sets static IP / DHCP and DNS. (NetSwitch.IpConfig)</summary>
public interface IIpConfigService
{
    Task<Result<bool>> SetStaticAsync(string alias, string ip, int prefixLength, string? gateway, CancellationToken ct = default);

    /// <summary>Switches to DHCP, removes the static gateway and resets DNS to automatic.</summary>
    Task<Result<bool>> SetDhcpAsync(string alias, CancellationToken ct = default);

    /// <summary>Both null/empty = reset DNS to automatic.</summary>
    Task<Result<bool>> SetDnsAsync(string alias, string? dns1, string? dns2, CancellationToken ct = default);
}

/// <summary>Detects and changes the VLAN ID of an adapter. (NetSwitch.Vlan)</summary>
public interface IVlanService
{
    /// <summary>Probes the driver: is VLAN supported, which registry keyword, current value.</summary>
    Task<Result<VlanCapability>> GetCapabilityAsync(string alias, CancellationToken ct = default);

    /// <summary>Sets the VLAN ID and waits until the adapter is Up again.</summary>
    Task<Result<bool>> SetVlanAsync(string alias, int vlanId, CancellationToken ct = default);
}

/// <summary>Loads and saves templates.json. (NetSwitch.Templates)</summary>
public interface ITemplateRepository
{
    Task<Result<IReadOnlyList<NetworkTemplate>>> LoadAsync(CancellationToken ct = default);
    Task<Result<bool>> SaveAsync(IEnumerable<NetworkTemplate> templates, CancellationToken ct = default);

    /// <summary>Writes templates to another file, to share with a colleague.</summary>
    Task<Result<bool>> ExportAsync(string path, IEnumerable<NetworkTemplate> templates, CancellationToken ct = default);

    /// <summary>Reads templates from another file. Does not change templates.json.</summary>
    Task<Result<IReadOnlyList<NetworkTemplate>>> ImportAsync(string path, CancellationToken ct = default);
}

/// <summary>Saves the adapter config before apply, for rollback. (NetSwitch.Snapshot)</summary>
public interface ISnapshotService
{
    /// <summary>Returns the path of the saved snapshot file.</summary>
    Task<Result<string>> SaveAsync(AdapterInfo current, CancellationToken ct = default);
    Task<Result<AdapterInfo>> LoadLatestAsync(string alias, CancellationToken ct = default);
}

/// <summary>
/// Ping once, continuously, or several hosts in parallel. (NetSwitch.Ping)
/// Never throws: problems come back as PingResult with Status = Error and an ErrorMessage.
/// </summary>
public interface IPingService
{
    Task<PingResult> PingOnceAsync(string host, int timeoutMs = 1000, CancellationToken ct = default);

    /// <summary>One result per interval until ct is cancelled (like "ping -t"). Use with `await foreach`.</summary>
    IAsyncEnumerable<PingResult> PingContinuousAsync(string host, int intervalMs = 1000, int timeoutMs = 1000, CancellationToken ct = default);

    /// <summary>Pings all hosts at the same time (e.g. gateway + device after apply).</summary>
    Task<IReadOnlyList<PingResult>> PingManyAsync(IEnumerable<string> hosts, int timeoutMs = 1000, CancellationToken ct = default);
}

/// <summary>Checks a template before it is saved or applied. (NetSwitch.Validation)</summary>
public interface ITemplateValidator
{
    /// <summary>
    /// Returns all problems at once (empty list = valid).
    /// otherTemplates is used for the unique-name check.
    /// </summary>
    IReadOnlyList<ValidationError> Validate(NetworkTemplate template, IEnumerable<NetworkTemplate>? otherTemplates = null);
}

/// <summary>Runs the complete apply flow. (NetSwitch.Orchestration)</summary>
public interface IApplyOrchestrator
{
    /// <summary>
    /// Applies a template to one adapter. When it fails, Result.Value is still filled if the flow had started:
    /// ChangesStarted tells whether a rollback makes sense.
    /// </summary>
    Task<Result<ApplyReport>> ApplyAsync(NetworkTemplate template, string alias, IProgress<ApplyStep>? progress = null, CancellationToken ct = default);

    /// <summary>Back to the configuration from before the last apply. Safe to repeat.</summary>
    Task<Result<ApplyReport>> RollbackAsync(string alias, IProgress<ApplyStep>? progress = null, CancellationToken ct = default);
}

/// <summary>Runs all health checks and builds the report. Never throws. (NetSwitch.Diagnostics)</summary>
public interface IDiagnosticsService
{
    Task<DiagnosticsReport> RunAsync(CancellationToken ct = default);
}

/// <summary>Each module provides one; run from the Diagnostics menu.</summary>
public interface IHealthCheck
{
    string ModuleName { get; }
    Task<HealthResult> CheckAsync(CancellationToken ct = default);
}
