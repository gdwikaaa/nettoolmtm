namespace NetSwitch.Core.Logging;

/// <summary>Fixed log tag per module. Filter the log with e.g. "[VLAN]".</summary>
public static class LogTags
{
    public const string Core = "CORE";
    public const string Log = "LOG";
    public const string Validation = "VAL";
    public const string Shell = "PS";
    public const string Adapters = "ADP";
    public const string IpConfig = "NET";
    public const string Vlan = "VLAN";
    public const string Templates = "TPL";
    public const string Snapshot = "SNAP";
    public const string Ping = "PING";
    public const string Apply = "APPLY";
    public const string Diagnostics = "DIAG";
    public const string Ui = "UI";
}
