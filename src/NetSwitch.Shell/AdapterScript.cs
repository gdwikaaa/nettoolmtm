namespace NetSwitch.Shell;

/// <summary>Script fragment shared by the modules that change an adapter (IpConfig, Vlan).</summary>
public static class AdapterScript
{
    /// <summary>Appears in the error detail when the adapter does not exist → callers map it to ADP-001.</summary>
    public const string NotFoundMarker = "NETSWITCH_ADAPTER_NOT_FOUND";

    /// <summary>
    /// Sets $adapter to the adapter with exactly this name.
    /// "-Name X" / "-InterfaceAlias X" are avoided because they accept wildcards: a name with [ ] or * would match wrongly.
    /// </summary>
    public static string Find(string alias) => $$"""
        $adapter = Get-NetAdapter | Where-Object { $_.Name -eq {{PowerShellEscape.Quote(alias)}} } | Select-Object -First 1
        if (-not $adapter) { throw '{{NotFoundMarker}}' }

        """;
}
