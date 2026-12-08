using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Logging;

namespace NetSwitch.Shell;

/// <summary>
/// Runs scripts with Windows PowerShell 5.1 (powershell.exe, present on every Windows 10/11).
/// - Script is sent with -EncodedCommand (Base64) → no command-line quoting problems.
/// - Every script is logged in full under tag [PS], so it can be copied and retried by hand.
/// - Timeout kills the process (PS-002); never hangs the app.
/// </summary>
public sealed class PowerShellRunner : IPowerShellRunner
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    // Raw string literal ("""...""""): text is taken as-is, no escaping of $ or quotes needed.
    // Stop on every error, hide progress bars, and output UTF-8 so adapter names with special characters survive.
    private const string Prelude = """
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
        """;

    private static readonly Regex CliXmlErrorRegex = new(@"<S S=""Error"">(.*?)</S>", RegexOptions.Singleline);

    private readonly IAppLogger _logger;
    private readonly string _powerShellPath;

    public PowerShellRunner(IAppLogger logger, string powerShellPath = "powershell.exe")
    {
        _logger = logger;
        _powerShellPath = powerShellPath;
    }

    public async Task<Result<PowerShellResult>> RunAsync(string script, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        TimeSpan limit = timeout ?? DefaultTimeout;
        _logger.Info(LogTags.Shell, $"Run (timeout {Seconds(limit)}s):{Environment.NewLine}{script.Trim()}");

        var startInfo = new ProcessStartInfo(_powerShellPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        // ArgumentList quotes each argument correctly for us.
        foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", Encode(WrapScript(script)) })
        {
            startInfo.ArgumentList.Add(argument);
        }

        // `using var`: the process handle is released when this method ends.
        using var process = new Process { StartInfo = startInfo };
        var stopwatch = Stopwatch.StartNew();

        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            _logger.Error(LogTags.Shell, $"[{ErrorCodes.Ps.StartFailed}] Cannot start '{_powerShellPath}': {ex.Message}");
            return Result<PowerShellResult>.Failure(ErrorCodes.Ps.StartFailed, "PowerShell tidak bisa dijalankan.", ex.Message);
        }

        // One token that fires on EITHER the caller's cancel OR the timeout.
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(limit);

        // Read stdout and stderr at the same time; reading one after the other can deadlock.
        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
        Task<string> stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);

        try
        {
            // ConfigureAwait(false): library code does not need to come back to the UI thread.
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            string stdout = await stdoutTask.ConfigureAwait(false);
            string stderr = await stderrTask.ConfigureAwait(false);
            stopwatch.Stop();

            var output = new PowerShellResult(stdout.Trim(), CleanStdErr(stderr), process.ExitCode, stopwatch.Elapsed);

            if (output.ExitCode != 0)
            {
                _logger.Error(LogTags.Shell,
                    $"[{ErrorCodes.Ps.CmdletError}] Exit {output.ExitCode} after {Seconds(output.Duration)}s: {output.StdErr}");
                return Result<PowerShellResult>.Failure(ErrorCodes.Ps.CmdletError,
                    $"Perintah PowerShell gagal: {FirstLine(output.StdErr)}", output.StdErr);
            }

            _logger.Info(LogTags.Shell, $"OK in {Seconds(output.Duration)}s");
            return Result<PowerShellResult>.Success(output);
        }
        catch (OperationCanceledException)
        {
            KillQuietly(process);
            await ObserveQuietly(stdoutTask, stderrTask).ConfigureAwait(false);

            if (ct.IsCancellationRequested)
            {
                _logger.Warn(LogTags.Shell, $"[{ErrorCodes.Ps.Cancelled}] Cancelled by caller.");
                return Result<PowerShellResult>.Failure(ErrorCodes.Ps.Cancelled, "Perintah PowerShell dibatalkan.");
            }

            _logger.Error(LogTags.Shell, $"[{ErrorCodes.Ps.Timeout}] Timeout after {Seconds(limit)}s, process killed.");
            return Result<PowerShellResult>.Failure(ErrorCodes.Ps.Timeout,
                $"PowerShell tidak selesai dalam {Seconds(limit)} detik.");
        }
    }

    /// <summary>Prelude + script inside try/catch, so any error ends up as one clear line on stderr with exit code 1.</summary>
    internal static string WrapScript(string script) =>
        Prelude + "\ntry {\n" + script + "\n} catch {\n    [Console]::Error.WriteLine($_.Exception.Message)\n    exit 1\n}\n";

    /// <summary>-EncodedCommand expects Base64 of the UTF-16 ("Unicode") bytes.</summary>
    private static string Encode(string script) => Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

    /// <summary>
    /// powershell.exe sometimes writes errors as CLIXML ("#&lt; CLIXML" + XML).
    /// Turn that into plain text; normal text is returned trimmed.
    /// </summary>
    internal static string CleanStdErr(string stderr)
    {
        if (!stderr.Contains("#< CLIXML", StringComparison.Ordinal))
        {
            return stderr.Trim();
        }

        IEnumerable<string> errors = CliXmlErrorRegex.Matches(stderr)
            .Select(m => WebUtility.HtmlDecode(m.Groups[1].Value).Replace("_x000D__x000A_", "\n").Trim())
            .Where(text => text.Length > 0);

        return string.Join("\n", errors);
    }

    private static string FirstLine(string text)
    {
        string first = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
        return first.Length > 0 ? first : "(tidak ada pesan error)";
    }

    private static string Seconds(TimeSpan time) => time.TotalSeconds.ToString("0.00", CultureInfo.InvariantCulture);

    private static void KillQuietly(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // Already exited or no access — nothing more to do.
        }
    }

    /// <summary>Wait for the read tasks to finish so their exceptions are not left unobserved.</summary>
    private static async Task ObserveQuietly(params Task[] tasks)
    {
        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Expected after kill/cancel.
        }
    }
}
