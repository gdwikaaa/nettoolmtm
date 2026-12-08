namespace NetSwitch.Core.Models;

public enum HealthStatus
{
    Ok,
    Warning,
    Error,
}

/// <summary>Result of one module's health check (one row in the Diagnostics window).</summary>
public sealed record HealthResult(string ModuleName, HealthStatus Status, string Message, string? Detail = null);
