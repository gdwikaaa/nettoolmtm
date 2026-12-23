namespace NetSwitch.Core.Models;

/// <summary>Result of all health checks, plus the text for the "Copy laporan" button.</summary>
public sealed record DiagnosticsReport(IReadOnlyList<HealthResult> Results, string Text);
