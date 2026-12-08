using NetSwitch.Core;

namespace NetSwitch.Shell;

/// <summary>Output of one PowerShell run.</summary>
public sealed record PowerShellResult(string StdOut, string StdErr, int ExitCode, TimeSpan Duration);

/// <summary>
/// Runs a PowerShell script. Adapters / IpConfig / Vlan depend on this interface,
/// so their unit tests can use a fake runner instead of real PowerShell.
/// </summary>
public interface IPowerShellRunner
{
    /// <summary>
    /// Runs the script. Values from the user must be inserted with <see cref="PowerShellEscape.Quote"/>.
    /// Errors: PS-001 (cannot start), PS-002 (timeout), PS-003 (script failed), PS-004 (cancelled).
    /// </summary>
    Task<Result<PowerShellResult>> RunAsync(string script, TimeSpan? timeout = null, CancellationToken ct = default);
}
