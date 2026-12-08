using NetSwitch.Core;
using NetSwitch.Shell;

namespace NetSwitch.Adapters.Tests;

/// <summary>
/// Pretends to be PowerShell: returns a prepared answer and remembers the script it got.
/// This is why services depend on IPowerShellRunner instead of the real class.
/// </summary>
internal sealed class FakePowerShellRunner : IPowerShellRunner
{
    private readonly Result<PowerShellResult> _answer;

    public FakePowerShellRunner(Result<PowerShellResult> answer)
    {
        _answer = answer;
    }

    public string? LastScript { get; private set; }

    public static FakePowerShellRunner Returning(string stdout) =>
        new(Result<PowerShellResult>.Success(new PowerShellResult(stdout, "", 0, TimeSpan.Zero)));

    public Task<Result<PowerShellResult>> RunAsync(string script, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        LastScript = script;
        return Task.FromResult(_answer);
    }
}
