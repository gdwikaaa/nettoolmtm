using NetSwitch.Core;
using NetSwitch.Core.Interfaces;
using NetSwitch.Shell;

namespace NetSwitch.IpConfig.Tests;

/// <summary>Records every script; never touches the real network.</summary>
internal sealed class FakePowerShellRunner(Result<PowerShellResult> answer) : IPowerShellRunner
{
    public List<string> Scripts { get; } = [];

    public static FakePowerShellRunner Ok(string stdout = "") =>
        new(Result<PowerShellResult>.Success(new PowerShellResult(stdout, "", 0, TimeSpan.Zero)));

    public static FakePowerShellRunner Failing(string code, string detail) =>
        new(Result<PowerShellResult>.Failure(code, "failed", detail));

    public Task<Result<PowerShellResult>> RunAsync(string script, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        Scripts.Add(script);
        return Task.FromResult(answer);
    }
}

/// <summary>IP service that always gives the same answer and counts its calls.</summary>
internal sealed class FakeIpConfigService(Result<bool> answer) : IIpConfigService
{
    public int Calls { get; private set; }

    public Task<Result<bool>> SetStaticAsync(string alias, string ip, int prefixLength, string? gateway, CancellationToken ct = default) => Answer();
    public Task<Result<bool>> SetDhcpAsync(string alias, CancellationToken ct = default) => Answer();
    public Task<Result<bool>> SetDnsAsync(string alias, string? dns1, string? dns2, CancellationToken ct = default) => Answer();

    private Task<Result<bool>> Answer()
    {
        Calls++;
        return Task.FromResult(answer);
    }
}
