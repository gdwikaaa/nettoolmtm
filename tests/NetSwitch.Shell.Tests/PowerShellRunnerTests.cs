using NetSwitch.Core;
using NetSwitch.Core.Logging;

namespace NetSwitch.Shell.Tests;

/// <summary>
/// These tests start the real powershell.exe (read-only scripts, nothing is changed).
/// Each takes ~0.5–1 s.
/// </summary>
public class PowerShellRunnerTests
{
    private readonly PowerShellRunner _runner = new(NullAppLogger.Instance);

    [Fact]
    public async Task Run_SimpleScript_ReturnsStdOut()
    {
        Result<PowerShellResult> result = await _runner.RunAsync("Write-Output 'hello'");

        Assert.True(result.Ok);
        Assert.Equal("hello", result.Value!.StdOut);
        Assert.Equal(0, result.Value.ExitCode);
    }

    [Fact]
    public async Task Run_QuotedValue_RoundTripsExactly()
    {
        // Quotes, smart quotes, $variables and non-ASCII must come back unchanged.
        const string tricky = "Kantor's ‘LAN’ $env:PATH `n é ñ";

        Result<PowerShellResult> result = await _runner.RunAsync($"Write-Output {PowerShellEscape.Quote(tricky)}");

        Assert.True(result.Ok, result.Error?.ToString());
        Assert.Equal(tricky, result.Value!.StdOut);
    }

    [Fact]
    public async Task Run_FailingCmdlet_IsPs003WithMessage()
    {
        Result<PowerShellResult> result = await _runner.RunAsync("Get-Item 'C:\\this\\path\\does\\not\\exist'");

        Assert.False(result.Ok);
        Assert.Equal("PS-003", result.Error!.Code);
        Assert.Contains("does not exist", result.Error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Run_TooSlow_IsPs002()
    {
        Result<PowerShellResult> result = await _runner.RunAsync("Start-Sleep -Seconds 20", TimeSpan.FromSeconds(2));

        Assert.False(result.Ok);
        Assert.Equal("PS-002", result.Error!.Code);
    }

    [Fact]
    public async Task Run_CancelledByCaller_IsPs004()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        Result<PowerShellResult> result = await _runner.RunAsync("Start-Sleep -Seconds 20", ct: cts.Token);

        Assert.False(result.Ok);
        Assert.Equal("PS-004", result.Error!.Code);
    }

    [Fact]
    public async Task Run_MissingExecutable_IsPs001()
    {
        var runner = new PowerShellRunner(NullAppLogger.Instance, powerShellPath: "no-such-powershell-xyz.exe");

        Result<PowerShellResult> result = await runner.RunAsync("Write-Output 1");

        Assert.False(result.Ok);
        Assert.Equal("PS-001", result.Error!.Code);
    }

    [Fact]
    public void CleanStdErr_ExtractsCliXmlErrors()
    {
        const string clixml = "#< CLIXML\r\n<Objs Version=\"1.1.0.1\"><S S=\"Error\">Something &amp; broke_x000D__x000A_</S></Objs>";

        Assert.Equal("Something & broke", PowerShellRunner.CleanStdErr(clixml));
    }

    [Fact]
    public async Task HealthCheck_OnThisMachine_IsOk()
    {
        var check = new ShellHealthCheck(_runner);

        var result = await check.CheckAsync();

        Assert.Equal(NetSwitch.Core.Models.HealthStatus.Ok, result.Status);
    }
}
