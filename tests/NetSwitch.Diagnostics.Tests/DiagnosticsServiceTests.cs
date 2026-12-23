using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Diagnostics.Tests;

public class DiagnosticsServiceTests
{
    private static readonly AppEnvironment Admin = new("1.2.3", "Windows X", IsAdministrator: true);

    private sealed class FakeCheck(string name, Func<Task<HealthResult>> run) : IHealthCheck
    {
        public string ModuleName => name;
        public Task<HealthResult> CheckAsync(CancellationToken ct = default) => run();
    }

    private static FakeCheck Check(string name, HealthStatus status, string? detail = null, int delayMs = 0) =>
        new(name, async () =>
        {
            await Task.Delay(delayMs);
            return new HealthResult(name, status, $"{name} message", detail);
        });

    private static Task<DiagnosticsReport> RunAsync(params IHealthCheck[] checks) =>
        new DiagnosticsService(checks, Admin, () => ["log line"], NullAppLogger.Instance).RunAsync();

    [Fact]
    public async Task Results_KeepOrder_AndTextContainsEverything()
    {
        DiagnosticsReport report = await RunAsync(
            Check("SLOW", HealthStatus.Ok, delayMs: 50), Check("B", HealthStatus.Warning, "first\nsecond"), Check("C", HealthStatus.Error));

        Assert.Equal(["SLOW", "B", "C"], report.Results.Select(r => r.ModuleName));
        Assert.Contains("✅ [SLOW]", report.Text);
        Assert.Contains("⚠️ [B]", report.Text);
        Assert.Contains("     second", report.Text);
        Assert.Contains("❌ [C]", report.Text);
        Assert.Contains("1 OK, 1 peringatan, 1 error", report.Text);
        Assert.Contains("NetSwitch 1.2.3, Windows X", report.Text);
        Assert.Contains("log line", report.Text);
    }

    [Fact]
    public async Task CrashingCheck_BecomesErrorRow()
    {
        DiagnosticsReport report = await RunAsync(
            new FakeCheck("DIRECT", () => throw new InvalidOperationException("boom")),
            new FakeCheck("ASYNC", async () => { await Task.Yield(); throw new InvalidOperationException("bang"); }),
            Check("FINE", HealthStatus.Ok));

        Assert.Equal([HealthStatus.Error, HealthStatus.Error, HealthStatus.Ok], report.Results.Select(r => r.Status));
        Assert.Contains("boom", report.Results[0].Message);
    }

    [Fact]
    public async Task LogTail_IsReadBeforeTheChecksRun()
    {
        var log = new List<string> { "real problem" };
        var check = new FakeCheck("A", () =>
        {
            log.Add("noise from the check");
            return Task.FromResult(new HealthResult("A", HealthStatus.Ok, "ok"));
        });

        DiagnosticsReport report = await new DiagnosticsService([check], Admin, () => log.ToList(), NullAppLogger.Instance).RunAsync();

        Assert.Contains("real problem", report.Text);
        Assert.DoesNotContain("noise", report.Text);
    }

    [Fact]
    public async Task AppCheck_WithoutAdministrator_IsApp001()
    {
        Assert.Equal(HealthStatus.Ok, (await new AppHealthCheck(Admin).CheckAsync()).Status);

        HealthResult result = await new AppHealthCheck(Admin with { IsAdministrator = false }).CheckAsync();
        Assert.Equal(HealthStatus.Error, result.Status);
        Assert.Contains("APP-001", result.Message);
    }
}
