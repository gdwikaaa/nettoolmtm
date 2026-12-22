namespace NetSwitch.Core.Errors;

/// <summary>
/// Every error code in the app, grouped per module. The prefix tells which module failed.
/// Rule: a new code must be added here AND in the module's README.md.
/// </summary>
public static class ErrorCodes
{
    /// <summary>App / UI (NetSwitch.App)</summary>
    public static class App
    {
        public const string NotAdministrator = "APP-001";
    }

    /// <summary>Template validation (NetSwitch.Validation)</summary>
    public static class Val
    {
        public const string NameEmpty = "VAL-001";
        public const string NameDuplicate = "VAL-002";
        public const string GatewayOtherSubnet = "VAL-003";
        public const string IpInvalid = "VAL-004";
        public const string PrefixOutOfRange = "VAL-005";
        public const string IpNetworkOrBroadcast = "VAL-006";
        public const string IpReserved = "VAL-007";
        public const string GatewayInvalid = "VAL-008";
        public const string GatewayEqualsIp = "VAL-009";
        public const string Dns1Invalid = "VAL-010";
        public const string Dns2Invalid = "VAL-011";
        public const string Dns2WithoutDns1 = "VAL-012";
        public const string VlanOutOfRange = "VAL-013";
        public const string PingTargetInvalid = "VAL-014";
    }

    /// <summary>PowerShell runner (NetSwitch.Shell)</summary>
    public static class Ps
    {
        public const string StartFailed = "PS-001";
        public const string Timeout = "PS-002";
        public const string CmdletError = "PS-003";
        public const string Cancelled = "PS-004";
    }

    /// <summary>Adapters (NetSwitch.Adapters)</summary>
    public static class Adp
    {
        public const string NotFound = "ADP-001";
        public const string OutputUnreadable = "ADP-002";
    }

    /// <summary>IP configuration (NetSwitch.IpConfig)</summary>
    public static class Net
    {
        public const string SetIpFailed = "NET-001";
        public const string SetDnsFailed = "NET-002";
        public const string InvalidInput = "NET-003";
        public const string AdapterNotReady = "NET-004";
    }

    /// <summary>VLAN (NetSwitch.Vlan)</summary>
    public static class Vlan
    {
        public const string NotSupported = "VLAN-001";
        public const string SetFailed = "VLAN-002";
        public const string AdapterNotUp = "VLAN-003";
        public const string OutOfRange = "VLAN-004";
        public const string ReadFailed = "VLAN-005";
    }

    /// <summary>Templates file (NetSwitch.Templates)</summary>
    public static class Tpl
    {
        public const string FileCorrupt = "TPL-001";
        public const string SaveFailed = "TPL-002";
        public const string NewerVersion = "TPL-003";
        public const string ReadFailed = "TPL-004";
    }

    /// <summary>Snapshots (NetSwitch.Snapshot)</summary>
    public static class Snap
    {
        public const string NotFound = "SNAP-001";
        public const string SaveFailed = "SNAP-002";
    }

    /// <summary>Ping (NetSwitch.Ping)</summary>
    public static class Ping
    {
        public const string InvalidHost = "PING-001";
        public const string HostNotFound = "PING-002";
    }

    /// <summary>Apply flow (NetSwitch.Orchestration)</summary>
    public static class Apply
    {
        public const string VerifyMismatch = "APPLY-001";
        public const string AlreadyRunning = "APPLY-002";
    }
}
