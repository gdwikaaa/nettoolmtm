using System.Diagnostics;
using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Orchestration;

/// <summary>
/// The complete apply flow: check → snapshot → VLAN → IP → DNS → verify → ping.
/// Stops at the first failed step. VLAN comes before IP because changing it restarts the adapter.
/// </summary>
public sealed class ApplyOrchestrator : IApplyOrchestrator
{
    private const int TotalSteps = 7;
    private const int VerifyAttempts = 4;
    private const int PingAttempts = 5;

    private readonly ITemplateValidator _validator;
    private readonly IAdapterService _adapters;
    private readonly IVlanService _vlan;
    private readonly IIpConfigService _ipConfig;
    private readonly ISnapshotService _snapshots;
    private readonly IPingService _ping;
    private readonly IAppLogger _logger;
    private readonly TimeSpan _retryDelay;
    private readonly SemaphoreSlim _onlyOne = new(1, 1); // lets one apply in at a time

    public ApplyOrchestrator(
        ITemplateValidator validator, IAdapterService adapters, IVlanService vlan, IIpConfigService ipConfig,
        ISnapshotService snapshots, IPingService ping, IAppLogger logger, TimeSpan? retryDelay = null)
    {
        _validator = validator;
        _adapters = adapters;
        _vlan = vlan;
        _ipConfig = ipConfig;
        _snapshots = snapshots;
        _ping = ping;
        _logger = logger;
        _retryDelay = retryDelay ?? TimeSpan.FromSeconds(1);
    }

    public Task<Result<ApplyReport>> ApplyAsync(
        NetworkTemplate template, string alias, IProgress<ApplyStep>? progress = null, CancellationToken ct = default) =>
        RunExclusiveAsync(() => ApplyCoreAsync(template, alias, takeSnapshot: true, progress, ct));

    public Task<Result<ApplyReport>> RollbackAsync(string alias, IProgress<ApplyStep>? progress = null, CancellationToken ct = default) =>
        RunExclusiveAsync(async () =>
        {
            Result<AdapterInfo> snapshot = await _snapshots.LoadLatestAsync(alias, ct).ConfigureAwait(false);
            if (!snapshot.Ok)
            {
                return Result<ApplyReport>.Failure(snapshot.Error!);
            }

            // No new snapshot: if the rollback stops halfway, the good snapshot must stay the latest one.
            return await ApplyCoreAsync(SnapshotTemplate.From(snapshot.Value!), alias, takeSnapshot: false, progress, ct).ConfigureAwait(false);
        });

    private async Task<Result<ApplyReport>> RunExclusiveAsync(Func<Task<Result<ApplyReport>>> action)
    {
        if (!await _onlyOne.WaitAsync(TimeSpan.Zero).ConfigureAwait(false))
        {
            return Result<ApplyReport>.Failure(ErrorCodes.Apply.AlreadyRunning, "Proses apply lain masih berjalan.");
        }

        try
        {
            return await action().ConfigureAwait(false);
        }
        finally
        {
            _onlyOne.Release();
        }
    }

    private async Task<Result<ApplyReport>> ApplyCoreAsync(
        NetworkTemplate template, string alias, bool takeSnapshot, IProgress<ApplyStep>? progress, CancellationToken ct)
    {
        _logger.Info(LogTags.Apply, $"===== '{template.Name}' -> '{alias}' =====");
        var steps = new StepReporter(_logger, progress);
        var report = new ApplyReport();

        // A failed Result that still carries the report, so the UI knows whether a rollback makes sense.
        Result<ApplyReport> Stop(AppError error)
        {
            steps.Finish(ApplyStepStatus.Failed, error.ToString());
            return new Result<ApplyReport>(false, report, error);
        }

        // ---------- 1. check ----------
        steps.Start(1, "Pemeriksaan");
        if (_validator.Validate(template).FirstOrDefault() is { } invalid)
        {
            return Stop(invalid.Error);
        }

        Result<(AdapterInfo Info, bool VlanSupported)> before = await ReadAsync(alias, ct).ConfigureAwait(false);
        if (!before.Ok)
        {
            return Stop(before.Error!);
        }

        AdapterInfo current = before.Value.Info;
        if (template.VlanId != 0 && !before.Value.VlanSupported)
        {
            return Stop(new AppError(ErrorCodes.Vlan.NotSupported, $"Driver adapter '{alias}' tidak mendukung VLAN."));
        }
        steps.Finish(ApplyStepStatus.Ok);

        // ---------- 2. snapshot ----------
        steps.Start(2, "Snapshot");
        if (takeSnapshot)
        {
            Result<string> saved = await _snapshots.SaveAsync(current, ct).ConfigureAwait(false);
            if (!saved.Ok)
            {
                return Stop(saved.Error!); // nothing changed yet, and without a snapshot there is no way back
            }
            steps.Finish(ApplyStepStatus.Ok);
        }
        else
        {
            steps.Finish(ApplyStepStatus.Skipped);
        }

        // ---------- 3. VLAN ----------
        steps.Start(3, $"VLAN {template.VlanId}");
        if (!before.Value.VlanSupported || current.VlanId == template.VlanId)
        {
            steps.Finish(ApplyStepStatus.Skipped, before.Value.VlanSupported ? "sudah sesuai" : "driver tanpa VLAN");
        }
        else
        {
            report = report with { ChangesStarted = true };
            Result<bool> vlan = await _vlan.SetVlanAsync(alias, template.VlanId, ct).ConfigureAwait(false);
            if (!vlan.Ok)
            {
                return Stop(vlan.Error!);
            }
            steps.Finish(ApplyStepStatus.Ok);
        }

        // ---------- 4. IP ----------
        report = report with { ChangesStarted = true };
        steps.Start(4, template.UseDhcp ? "IP DHCP" : $"IP {template.IpAddress}/{template.PrefixLength}");
        Result<bool> ip = template.UseDhcp
            ? await _ipConfig.SetDhcpAsync(alias, ct).ConfigureAwait(false)
            : await _ipConfig.SetStaticAsync(alias, template.IpAddress!, template.PrefixLength, template.Gateway, ct).ConfigureAwait(false);
        if (!ip.Ok)
        {
            return Stop(ip.Error!);
        }
        steps.Finish(ApplyStepStatus.Ok);

        // ---------- 5. DNS ----------
        string[] dns = ConfigComparer.RequestedDns(template);
        steps.Start(5, $"DNS {(dns.Length == 0 ? "otomatis" : string.Join(", ", dns))}");
        if (template.UseDhcp && dns.Length == 0)
        {
            steps.Finish(ApplyStepStatus.Skipped, "sudah diatur bersama DHCP");
        }
        else
        {
            Result<bool> setDns = await _ipConfig
                .SetDnsAsync(alias, dns.ElementAtOrDefault(0), dns.ElementAtOrDefault(1), ct).ConfigureAwait(false);
            if (!setDns.Ok)
            {
                return Stop(setDns.Error!);
            }
            steps.Finish(ApplyStepStatus.Ok);
        }

        // ---------- 6. verify ----------
        steps.Start(6, "Verifikasi");
        Result<AdapterInfo> verified = await VerifyAsync(template, alias, ct).ConfigureAwait(false);
        if (!verified.Ok)
        {
            return Stop(verified.Error!);
        }

        AdapterInfo final = verified.Value!;
        report = report with { Final = final };
        if (template.UseDhcp && !HasLease(final))
        {
            steps.Finish(ApplyStepStatus.Warning, "belum mendapat IP dari server DHCP");
        }
        else
        {
            steps.Finish(ApplyStepStatus.Ok, $"{final.IpAddress}/{final.PrefixLength}");
        }

        // ---------- 7. ping ----------
        steps.Start(7, "Ping");
        IReadOnlyList<string> targets = template.PingTargets.Count > 0 ? template.PingTargets : final.Gateway is null ? [] : [final.Gateway];
        if (!template.PingAfterApply || targets.Count == 0)
        {
            steps.Finish(ApplyStepStatus.Skipped, template.PingAfterApply ? "tidak ada gateway/target" : "dimatikan di template");
        }
        else
        {
            IReadOnlyList<PingResult> pings = await PingAsync(targets, ct).ConfigureAwait(false);
            report = report with { Pings = pings };
            steps.Finish(
                pings.All(p => p.Status == PingStatus.Success) ? ApplyStepStatus.Ok : ApplyStepStatus.Warning,
                string.Join(", ", pings.Select(p => p.Status == PingStatus.Success ? $"{p.Host} {p.RoundtripMs} ms" : $"{p.Host} tidak membalas")));
        }

        _logger.Info(LogTags.Apply, $"===== '{template.Name}' done =====");
        return Result<ApplyReport>.Success(report);
    }

    /// <summary>Adapter configuration including the VLAN ID. Both reads run at the same time to save seconds.</summary>
    private async Task<Result<(AdapterInfo Info, bool VlanSupported)>> ReadAsync(string alias, CancellationToken ct)
    {
        Task<Result<IReadOnlyList<AdapterInfo>>> adaptersTask = _adapters.GetAdaptersAsync(physicalOnly: false, ct);
        Task<Result<VlanCapability>> vlanTask = _vlan.GetCapabilityAsync(alias, ct);
        Result<IReadOnlyList<AdapterInfo>> adapters = await adaptersTask.ConfigureAwait(false);
        Result<VlanCapability> vlan = await vlanTask.ConfigureAwait(false);

        if ((adapters.Error ?? vlan.Error) is { } error)
        {
            return Result<(AdapterInfo, bool)>.Failure(error);
        }

        AdapterInfo? info = adapters.Value!.FirstOrDefault(a => string.Equals(a.Alias, alias, StringComparison.OrdinalIgnoreCase));
        return info is null
            ? Result<(AdapterInfo, bool)>.Failure(ErrorCodes.Adp.NotFound, $"Adapter '{alias}' tidak ditemukan.")
            : Result<(AdapterInfo, bool)>.Success((info with { VlanId = vlan.Value!.CurrentValue }, vlan.Value.IsSupported));
    }

    /// <summary>Reads back and compares; tries again because Windows (and a DHCP server) may need a few seconds.</summary>
    private async Task<Result<AdapterInfo>> VerifyAsync(NetworkTemplate template, string alias, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            Result<(AdapterInfo Info, bool VlanSupported)> read = await ReadAsync(alias, ct).ConfigureAwait(false);
            if (!read.Ok)
            {
                return Result<AdapterInfo>.Failure(read.Error!);
            }

            AdapterInfo actual = read.Value.Info;
            IReadOnlyList<string> differences = ConfigComparer.Differences(template, actual);
            bool complete = differences.Count == 0 && (!template.UseDhcp || HasLease(actual));
            if (complete || attempt == VerifyAttempts)
            {
                return differences.Count == 0
                    ? Result<AdapterInfo>.Success(actual)
                    : Result<AdapterInfo>.Failure(ErrorCodes.Apply.VerifyMismatch,
                        $"Hasil tidak sesuai template. {string.Join("; ", differences)}.");
            }

            await Task.Delay(_retryDelay, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Right after a change the first pings often fail (address check, switch port), so failed hosts are retried.</summary>
    private async Task<IReadOnlyList<PingResult>> PingAsync(IReadOnlyList<string> targets, CancellationToken ct)
    {
        PingResult[] results = [.. await _ping.PingManyAsync(targets, ct: ct).ConfigureAwait(false)];
        for (int attempt = 2; attempt <= PingAttempts && results.Any(IsFailed); attempt++)
        {
            await Task.Delay(_retryDelay, ct).ConfigureAwait(false);
            for (int i = 0; i < results.Length; i++)
            {
                if (IsFailed(results[i]))
                {
                    results[i] = await _ping.PingOnceAsync(results[i].Host, ct: ct).ConfigureAwait(false);
                }
            }
        }
        return results;
    }

    private static bool IsFailed(PingResult result) => result.Status != PingStatus.Success;

    /// <summary>169.254.x.x is the address Windows picks itself when no DHCP server answers.</summary>
    private static bool HasLease(AdapterInfo info) =>
        info.IpAddress is not null && !info.IpAddress.StartsWith("169.254.", StringComparison.Ordinal);

    /// <summary>Sends every step to the log and to the UI, with its duration.</summary>
    private sealed class StepReporter(IAppLogger logger, IProgress<ApplyStep>? progress)
    {
        private readonly Stopwatch _stopwatch = new();
        private ApplyStep _step = new(0, TotalSteps, "", ApplyStepStatus.Running);

        public void Start(int number, string name)
        {
            _step = new ApplyStep(number, TotalSteps, name, ApplyStepStatus.Running);
            _stopwatch.Restart();
            progress?.Report(_step);
        }

        public void Finish(ApplyStepStatus status, string? detail = null)
        {
            _step = _step with { Status = status, Detail = detail, Duration = _stopwatch.Elapsed };
            LogLevel level = status switch
            {
                ApplyStepStatus.Failed => LogLevel.Error,
                ApplyStepStatus.Warning => LogLevel.Warn,
                _ => LogLevel.Info,
            };
            logger.Write(level, LogTags.Apply, _step.ToString());
            progress?.Report(_step);
        }
    }
}
