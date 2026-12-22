namespace NetSwitch.Core.Models;

public enum ApplyStepStatus
{
    Running,
    Ok,
    Skipped,
    Warning, // e.g. ping failed: worth showing, but not a failed apply
    Failed,
}

/// <summary>Progress of one apply step, e.g. "[3/7] VLAN 1069… OK (3.1s)".</summary>
public sealed record ApplyStep(int Number, int Total, string Name, ApplyStepStatus Status, string? Detail = null, TimeSpan? Duration = null)
{
    public override string ToString()
    {
        string status = Status switch
        {
            ApplyStepStatus.Running => "",
            ApplyStepStatus.Ok => " OK",
            ApplyStepStatus.Skipped => " dilewati",
            ApplyStepStatus.Warning => " perhatian",
            _ => " GAGAL",
        };
        string duration = Duration is { TotalSeconds: >= 0.1 } d ? $" ({d.TotalSeconds:0.0}s)" : "";
        string detail = string.IsNullOrEmpty(Detail) ? "" : $" — {Detail}";
        return $"[{Number}/{Total}] {Name}…{status}{duration}{detail}";
    }
}

/// <summary>What happened during an apply. Also filled (as Result.Value) when the apply failed.</summary>
public sealed record ApplyReport
{
    /// <summary>True once something may have changed on the adapter → a rollback makes sense.</summary>
    public bool ChangesStarted { get; init; }

    /// <summary>Configuration read back after the apply; null when it failed before that.</summary>
    public AdapterInfo? Final { get; init; }

    public IReadOnlyList<PingResult> Pings { get; init; } = [];
}
