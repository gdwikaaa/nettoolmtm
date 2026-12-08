namespace NetSwitch.Core.Models;

public enum PingStatus
{
    Success,
    TimedOut,
    Unreachable,
    Error,
}

/// <summary>One ping reply (or failure) — one line in the ping table.</summary>
public sealed record PingResult
{
    public string Host { get; init; } = "";
    public PingStatus Status { get; init; }
    public long? RoundtripMs { get; init; }
    public int? Ttl { get; init; }

    /// <summary>Who answered. Can differ from Host, e.g. a router reporting "unreachable".</summary>
    public string? ReplyAddress { get; init; }
    public DateTime Timestamp { get; init; }
    public string? ErrorMessage { get; init; }
}
