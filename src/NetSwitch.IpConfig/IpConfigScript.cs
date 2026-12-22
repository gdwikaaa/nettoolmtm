using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Logging;
using NetSwitch.Shell;

namespace NetSwitch.IpConfig;

/// <summary>What both implementations (cmdlet and netsh) share: finding the adapter, running, error mapping.</summary>
internal static class IpConfigScript
{
    private const string NotFoundMarker = "NETSWITCH_ADAPTER_NOT_FOUND";

    /// <summary>
    /// Sets $i to the interface index of the adapter with exactly this name.
    /// "-InterfaceAlias X" is avoided because it accepts wildcards: a name with [ ] or * would match wrongly.
    /// </summary>
    public static string FindAdapter(string alias) => $$"""
        $adapter = Get-NetAdapter | Where-Object { $_.Name -eq {{PowerShellEscape.Quote(alias)}} } | Select-Object -First 1
        if (-not $adapter) { throw '{{NotFoundMarker}}' }
        $i = $adapter.ifIndex

        """;

    /// <summary>
    /// Runs the script. A failed command (PS-003) becomes failCode (NET-001/NET-002) or ADP-001;
    /// timeout/cancel/start errors keep their own PS-xxx code.
    /// </summary>
    public static async Task<Result<bool>> RunAsync(
        IPowerShellRunner runner, IAppLogger logger, string script, string alias, string action, string failCode, CancellationToken ct)
    {
        Result<PowerShellResult> run = await runner.RunAsync(script, ct: ct).ConfigureAwait(false);
        if (run.Ok)
        {
            logger.Info(LogTags.IpConfig, $"{action} on '{alias}' OK");
            return Result<bool>.Success(true);
        }

        AppError error = run.Error!;
        if (error.Code == ErrorCodes.Ps.CmdletError)
        {
            string detail = error.Detail ?? error.Message;
            error = detail.Contains(NotFoundMarker, StringComparison.Ordinal)
                ? new AppError(ErrorCodes.Adp.NotFound, $"Adapter '{alias}' tidak ditemukan.")
                : new AppError(failCode, $"{action} pada '{alias}' gagal: {FirstLine(detail)}", detail);
        }

        logger.Error(LogTags.IpConfig, $"{action} on '{alias}' failed: {error}");
        return Result<bool>.Failure(error);
    }

    private static string FirstLine(string text) => text.Trim().Split('\n')[0].Trim();
}
