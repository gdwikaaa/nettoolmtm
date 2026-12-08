namespace NetSwitch.Core.Errors;

/// <summary>
/// An error with a module code (e.g. "VLAN-001"), a user-facing message (Indonesian)
/// and an optional technical detail (stderr, exception text, command) for the log.
/// </summary>
public sealed record AppError(string Code, string Message, string? Detail = null)
{
    /// <summary>Text shown in the UI, e.g. "[VLAN-001] Driver adapter 'Wi-Fi' tidak mendukung VLAN."</summary>
    public override string ToString() => $"[{Code}] {Message}";
}
